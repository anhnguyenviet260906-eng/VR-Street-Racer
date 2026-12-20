using UnityEngine;

namespace VRRacing
{
    /// <summary>
    /// Điều khiển vật lý xe bằng 4 WheelCollider (hệ thống dẫn động 4 bánh hoặc cầu sau),
    /// có chống lật (anti-roll), lực ép xuống đường (downforce) và đồng bộ mesh bánh xe.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class CarController : MonoBehaviour
    {
        [Header("Wheel Colliders")]
        public WheelCollider frontLeftCollider;
        public WheelCollider frontRightCollider;
        public WheelCollider rearLeftCollider;
        public WheelCollider rearRightCollider;

        [Header("Wheel Visuals")]
        public Transform frontLeftMesh;
        public Transform frontRightMesh;
        public Transform rearLeftMesh;
        public Transform rearRightMesh;

        [Header("Handling & Power")]
        public float maxMotorTorque = 2600f;
        public float maxBrakeTorque = 4800f;
        public float maxReverseTorque = 1400f;
        public float maxSteerAngle = 28f;
        public float highSpeedSteerAngle = 9f;
        public float topSpeedKmh = 185f;
        public bool allWheelDrive = true;

        [Header("Stability & Grip")]
        public Transform centerOfMass;
        public float antiRollStiffness = 7500f;
        public float downforce = 110f;
        public float lateralGrip = 5.5f;
        public float coastDragTorque = 180f;

        [Header("Boost & Lights")]
        public float boostForce = 9500f;
        public float boostDuration = 2.2f;
        public float maxBoostCharge = 100f;
        public Renderer[] brakeLightRenderers;
        public Color brakeLightColor = new Color(3.5f, 0.08f, 0.05f, 1f);
        public Renderer[] nitroExhaustRenderers;
        public Color nitroGlowColor = new Color(0.25f, 2.8f, 4.5f, 1f);

        [Header("Runtime State (Read Only)")]
        [Range(-1f, 1f)] public float steerInput;
        [Range(-1f, 1f)] public float throttleInput;
        [Range(0f, 1f)] public float brakeInput;
        public bool handbrake;
        public bool engineRunning = true;
        public bool controlsLocked = false;
        public float currentSpeedKmh { get; private set; }
        public float normalizedRpm { get; private set; }
        public float boostRemaining { get; private set; }
        public float boostCharge { get; private set; } = 100f;
        public float maxWheelSlip { get; private set; }

        Rigidbody m_Rb;
        static readonly int k_EmissionColor = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock m_Mpb;
        float m_CurrentSteerAngle;
        float m_FlippedTimer;
        float m_LastCrashFxTime;
        ParticleSystem m_SparkFx;
        ParticleSystem m_NitroFx;
        Quaternion m_RestFL = Quaternion.identity;
        Quaternion m_RestFR = Quaternion.identity;
        Quaternion m_RestRL = Quaternion.identity;
        Quaternion m_RestRR = Quaternion.identity;

        void Awake()
        {
            m_Rb = GetComponent<Rigidbody>();
            m_Mpb = new MaterialPropertyBlock();

            if (m_Rb.mass < 900f) m_Rb.mass = 1350f;
            m_Rb.linearDamping = 0.05f;
            m_Rb.angularDamping = 0.65f;
            m_Rb.interpolation = RigidbodyInterpolation.Interpolate;

            if (centerOfMass != null)
                m_Rb.centerOfMass = transform.InverseTransformPoint(centerOfMass.position);
            else
                m_Rb.centerOfMass = new Vector3(0f, -0.35f, 0.1f);

            TuneWheelFriction(frontLeftCollider, 1.75f, 2.0f);
            TuneWheelFriction(frontRightCollider, 1.75f, 2.0f);
            TuneWheelFriction(rearLeftCollider, 1.75f, 2.1f);
            TuneWheelFriction(rearRightCollider, 1.75f, 2.1f);

            Quaternion invCar = Quaternion.Inverse(transform.rotation);
            if (frontLeftMesh != null) m_RestFL = invCar * frontLeftMesh.rotation;
            if (frontRightMesh != null) m_RestFR = invCar * frontRightMesh.rotation;
            if (rearLeftMesh != null) m_RestRL = invCar * rearLeftMesh.rotation;
            if (rearRightMesh != null) m_RestRR = invCar * rearRightMesh.rotation;

            SetupCarParticleEffects();
        }

        void SetupCarParticleEffects()
        {
            Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                             ?? Shader.Find("Particles/Standard Unlit")
                             ?? Shader.Find("Sprites/Default");
            Material sparkMat = pShader != null ? new Material(pShader) : null;
            if (sparkMat != null)
            {
                sparkMat.color = new Color(1f, 0.78f, 0.25f, 1f);
                if (sparkMat.HasProperty("_BaseColor")) sparkMat.SetColor("_BaseColor", new Color(1f, 0.78f, 0.25f, 1f));
            }

            var sparkGo = new GameObject("CrashSparksFX");
            sparkGo.transform.SetParent(transform, false);
            m_SparkFx = sparkGo.AddComponent<ParticleSystem>();
            var sMain = m_SparkFx.main;
            sMain.playOnAwake = false;
            sMain.loop = false;
            sMain.duration = 0.35f;
            sMain.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            sMain.startSpeed = new ParticleSystem.MinMaxCurve(4f, 13f);
            sMain.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            sMain.startColor = new Color(1f, 0.75f, 0.22f, 1f);
            sMain.gravityModifier = 1.4f;
            sMain.simulationSpace = ParticleSystemSimulationSpace.World;
            var sEmit = m_SparkFx.emission;
            sEmit.enabled = false;
            var sShape = m_SparkFx.shape;
            sShape.shapeType = ParticleSystemShapeType.Sphere;
            sShape.radius = 0.18f;
            var sRen = sparkGo.GetComponent<ParticleSystemRenderer>();
            if (sRen != null && sparkMat != null) sRen.sharedMaterial = sparkMat;

            // Hiệu ứng khói lửa xanh Nitro ở đuôi xe
            Material nitroMat = pShader != null ? new Material(pShader) : null;
            if (nitroMat != null)
            {
                nitroMat.color = new Color(0.2f, 0.85f, 1f, 0.9f);
                if (nitroMat.HasProperty("_BaseColor")) nitroMat.SetColor("_BaseColor", new Color(0.2f, 0.85f, 1f, 0.9f));
            }

            var nitroGo = new GameObject("NitroExhaustFX");
            nitroGo.transform.SetParent(transform, false);
            nitroGo.transform.localPosition = new Vector3(0f, 0.32f, -2.05f);
            nitroGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            m_NitroFx = nitroGo.AddComponent<ParticleSystem>();
            var nMain = m_NitroFx.main;
            nMain.playOnAwake = false;
            nMain.loop = true;
            nMain.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.26f);
            nMain.startSpeed = new ParticleSystem.MinMaxCurve(6f, 11f);
            nMain.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            nMain.startColor = new Color(0.25f, 0.88f, 1f, 0.92f);
            nMain.simulationSpace = ParticleSystemSimulationSpace.World;
            var nEmit = m_NitroFx.emission;
            nEmit.rateOverTime = 45f;
            var nShape = m_NitroFx.shape;
            nShape.shapeType = ParticleSystemShapeType.Cone;
            nShape.angle = 14f;
            nShape.radius = 0.22f;
            var nRen = nitroGo.GetComponent<ParticleSystemRenderer>();
            if (nRen != null && nitroMat != null) nRen.sharedMaterial = nitroMat;
            m_NitroFx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void OnCollisionEnter(Collision collision)
        {
            float impact = collision.relativeVelocity.magnitude;
            if (impact < 4.5f || Time.time - m_LastCrashFxTime < 0.22f) return;
            if (collision.collider.GetComponentInParent<TrackObstacle>() != null) return;

            m_LastCrashFxTime = Time.time;
            if (m_SparkFx != null && collision.contactCount > 0)
            {
                m_SparkFx.transform.position = collision.GetContact(0).point;
                m_SparkFx.Emit(Mathf.Clamp(Mathf.RoundToInt(impact * 1.4f), 8, 22));
            }

            bool isPlayerCar = VehicleEntryExit.ActiveVehicle != null && VehicleEntryExit.ActiveVehicle.carController == this;
            if (isPlayerCar || impact > 8f)
                ProceduralSfx.PlayAt(ProceduralSfx.Crash, transform.position, Mathf.Clamp01(impact / 22f) * 0.75f);

            if (isPlayerCar)
            {
                float amp = Mathf.Clamp01(impact / 18f);
                Haptics.Both(amp, 0.14f);
                if (amp > 0.35f) Haptics.PhoneVibrate();
            }
        }

        public void SetInputs(float steer, float throttle, float brake, bool isHandbrake)
        {
            steerInput = Mathf.Clamp(steer, -1f, 1f);
            throttleInput = Mathf.Clamp(throttle, -1f, 1f);
            brakeInput = Mathf.Clamp01(brake);
            handbrake = isHandbrake;
        }

        public bool TryActivateBoost()
        {
            if (!engineRunning || controlsLocked || boostCharge < 35f || boostRemaining > 0.1f)
                return false;

            boostCharge = Mathf.Max(0f, boostCharge - 50f);
            boostRemaining = boostDuration;
            ProceduralSfx.PlayAt(ProceduralSfx.Boost, transform.position, 0.8f);
            return true;
        }

        public void RefillBoost(float amount)
        {
            boostCharge = Mathf.Clamp(boostCharge + amount, 0f, maxBoostCharge);
        }

        public void ResetUpright()
        {
            var pos = transform.position + Vector3.up * 0.8f;
            var yaw = transform.eulerAngles.y;
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            m_Rb.linearVelocity = Vector3.zero;
            m_Rb.angularVelocity = Vector3.zero;
        }

        void FixedUpdate()
        {
            if (frontLeftCollider == null || frontRightCollider == null ||
                rearLeftCollider == null || rearRightCollider == null)
                return;

            // Tự lật lại nếu xe bị lật ngửa quá 2 giây
            if (Vector3.Dot(transform.up, Vector3.up) < 0.25f)
            {
                m_FlippedTimer += Time.fixedDeltaTime;
                if (m_FlippedTimer > 2.0f)
                {
                    m_FlippedTimer = 0f;
                    ResetUpright();
                }
            }
            else
            {
                m_FlippedTimer = 0f;
            }

            float forwardSpeed = Vector3.Dot(m_Rb.linearVelocity, transform.forward);
            currentSpeedKmh = Mathf.Abs(forwardSpeed) * 3.6f;

            // Nạp lại một ít boost theo thời gian khi chạy nhanh.
            if (boostRemaining > 0f)
                boostRemaining = Mathf.Max(0f, boostRemaining - Time.fixedDeltaTime);
            else
                boostCharge = Mathf.Min(maxBoostCharge, boostCharge + Time.fixedDeltaTime * 4f);

            float speedFactor = Mathf.Clamp01(currentSpeedKmh / topSpeedKmh);
            float targetSteerLimit = Mathf.Lerp(maxSteerAngle, highSpeedSteerAngle, Mathf.Sqrt(speedFactor));
            float targetSteer = (controlsLocked ? 0f : steerInput) * targetSteerLimit;
            m_CurrentSteerAngle = Mathf.Lerp(m_CurrentSteerAngle, targetSteer, Time.fixedDeltaTime * 16f);

            frontLeftCollider.steerAngle = m_CurrentSteerAngle;
            frontRightCollider.steerAngle = m_CurrentSteerAngle;

            float motor = 0f;
            float brake = 0f;

            if (controlsLocked || !engineRunning)
            {
                brake = maxBrakeTorque;
            }
            else
            {
                if (brakeInput > 0.05f)
                {
                    // Nếu đang đi tiến nhanh -> phanh; nếu gần đứng yên -> lùi.
                    if (forwardSpeed > 1.5f)
                        brake = brakeInput * maxBrakeTorque;
                    else
                        motor = -brakeInput * maxReverseTorque;
                }
                else if (throttleInput > 0.02f)
                {
                    if (forwardSpeed < -1.5f)
                        brake = throttleInput * maxBrakeTorque;
                    else if (currentSpeedKmh < topSpeedKmh)
                        motor = throttleInput * maxMotorTorque;
                }
                else if (throttleInput < -0.02f)
                {
                    if (forwardSpeed > 1.5f)
                        brake = -throttleInput * maxBrakeTorque;
                    else
                        motor = throttleInput * maxReverseTorque;
                }
                else
                {
                    // Phanh động cơ nhẹ khi nhả ga để xe giảm tốc tự nhiên
                    brake = coastDragTorque;
                }

                if (handbrake)
                {
                    brake = Mathf.Max(brake, maxBrakeTorque * 1.2f);
                    motor = 0f;
                }
            }

            if (allWheelDrive)
            {
                float split = motor * 0.5f;
                frontLeftCollider.motorTorque = split;
                frontRightCollider.motorTorque = split;
                rearLeftCollider.motorTorque = split;
                rearRightCollider.motorTorque = split;
            }
            else
            {
                frontLeftCollider.motorTorque = 0f;
                frontRightCollider.motorTorque = 0f;
                rearLeftCollider.motorTorque = motor;
                rearRightCollider.motorTorque = motor;
            }

            frontLeftCollider.brakeTorque = handbrake ? 0f : brake * 0.65f;
            frontRightCollider.brakeTorque = handbrake ? 0f : brake * 0.65f;
            rearLeftCollider.brakeTorque = handbrake ? maxBrakeTorque * 1.4f : brake * 0.45f;
            rearRightCollider.brakeTorque = handbrake ? maxBrakeTorque * 1.4f : brake * 0.45f;

            // Boost
            if (boostRemaining > 0f && !controlsLocked && engineRunning)
                m_Rb.AddForce(transform.forward * boostForce, ForceMode.Force);

            // Downforce, Anti-roll & Chống trượt ngang (Lateral Grip giúp vào cua bám đường, không bị văng/trôi)
            m_Rb.AddForce(-transform.up * (downforce * m_Rb.linearVelocity.magnitude), ForceMode.Force);
            ApplyAntiRoll(frontLeftCollider, frontRightCollider);
            ApplyAntiRoll(rearLeftCollider, rearRightCollider);
            ApplyLateralGrip();

            // Ước lượng RPM + độ trượt bánh để EngineAudio sử dụng
            float avgRpm = (Mathf.Abs(rearLeftCollider.rpm) + Mathf.Abs(rearRightCollider.rpm)) * 0.5f;
            float gearRatio = Mathf.Clamp01((currentSpeedKmh % 48f) / 48f);
            float baseRpm = engineRunning ? 0.18f : 0f;
            normalizedRpm = Mathf.Clamp01(Mathf.Max(baseRpm, gearRatio * 0.65f + Mathf.Clamp01(avgRpm / 1600f) * 0.35f + Mathf.Abs(throttleInput) * 0.15f));

            UpdateSlip();
            UpdateBrakeLights(brake > 50f || handbrake);
            UpdateNitroVisuals(boostRemaining > 0.05f && !controlsLocked && engineRunning);
            UpdateWheelVisual(frontLeftCollider, frontLeftMesh, m_RestFL);
            UpdateWheelVisual(frontRightCollider, frontRightMesh, m_RestFR);
            UpdateWheelVisual(rearLeftCollider, rearLeftMesh, m_RestRL);
            UpdateWheelVisual(rearRightCollider, rearRightMesh, m_RestRR);
        }

        void ApplyLateralGrip()
        {
            if (handbrake) return;
            int groundedCount = 0;
            if (frontLeftCollider.isGrounded) groundedCount++;
            if (frontRightCollider.isGrounded) groundedCount++;
            if (rearLeftCollider.isGrounded) groundedCount++;
            if (rearRightCollider.isGrounded) groundedCount++;
            if (groundedCount < 2) return;

            float lateralSpeed = Vector3.Dot(m_Rb.linearVelocity, transform.right);
            m_Rb.AddForce(-transform.right * (lateralSpeed * lateralGrip * m_Rb.mass), ForceMode.Force);

            // Ổn định hướng thẳng khi người chơi nhả lái
            if (Mathf.Abs(steerInput) < 0.05f)
            {
                Vector3 angVel = m_Rb.angularVelocity;
                angVel.y = Mathf.Lerp(angVel.y, 0f, Time.fixedDeltaTime * 6f);
                m_Rb.angularVelocity = angVel;
            }
        }

        static void TuneWheelFriction(WheelCollider wc, float fwdStiff, float sideStiff)
        {
            if (wc == null) return;
            var fwd = wc.forwardFriction;
            fwd.extremumSlip = 0.4f;
            fwd.extremumValue = 1.6f;
            fwd.asymptoteSlip = 0.8f;
            fwd.asymptoteValue = 1.2f;
            fwd.stiffness = Mathf.Max(fwd.stiffness, fwdStiff);
            wc.forwardFriction = fwd;

            var side = wc.sidewaysFriction;
            side.extremumSlip = 0.28f;
            side.extremumValue = 1.8f;
            side.asymptoteSlip = 0.65f;
            side.asymptoteValue = 1.4f;
            side.stiffness = Mathf.Max(side.stiffness, sideStiff);
            wc.sidewaysFriction = side;
        }

        void ApplyAntiRoll(WheelCollider left, WheelCollider right)
        {
            float travelL = 1f;
            float travelR = 1f;

            bool groundedL = left.GetGroundHit(out WheelHit hitL);
            if (groundedL)
                travelL = (-left.transform.InverseTransformPoint(hitL.point).y - left.radius) / Mathf.Max(0.01f, left.suspensionDistance);

            bool groundedR = right.GetGroundHit(out WheelHit hitR);
            if (groundedR)
                travelR = (-right.transform.InverseTransformPoint(hitR.point).y - right.radius) / Mathf.Max(0.01f, right.suspensionDistance);

            float antiRollForce = (travelL - travelR) * antiRollStiffness;
            if (groundedL)
                m_Rb.AddForceAtPosition(left.transform.up * -antiRollForce, left.transform.position);
            if (groundedR)
                m_Rb.AddForceAtPosition(right.transform.up * antiRollForce, right.transform.position);
        }

        void UpdateSlip()
        {
            float maxSlip = 0f;
            WheelCollider[] wheels = { frontLeftCollider, frontRightCollider, rearLeftCollider, rearRightCollider };
            foreach (var w in wheels)
            {
                if (w.GetGroundHit(out var hit))
                    maxSlip = Mathf.Max(maxSlip, Mathf.Abs(hit.sidewaysSlip) + Mathf.Abs(hit.forwardSlip) * 0.5f);
            }
            maxWheelSlip = maxSlip;
        }

        void UpdateBrakeLights(bool braking)
        {
            if (brakeLightRenderers == null || brakeLightRenderers.Length == 0) return;
            foreach (var r in brakeLightRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(m_Mpb);
                m_Mpb.SetColor(k_EmissionColor, braking ? brakeLightColor : Color.black);
                r.SetPropertyBlock(m_Mpb);
            }
        }

        void UpdateNitroVisuals(bool boosting)
        {
            if (m_NitroFx != null)
            {
                if (boosting && !m_NitroFx.isPlaying) m_NitroFx.Play();
                else if (!boosting && m_NitroFx.isPlaying) m_NitroFx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }

            if (nitroExhaustRenderers != null && nitroExhaustRenderers.Length > 0)
            {
                foreach (var r in nitroExhaustRenderers)
                {
                    if (r == null) continue;
                    r.enabled = boosting;
                    r.GetPropertyBlock(m_Mpb);
                    m_Mpb.SetColor(k_EmissionColor, boosting ? nitroGlowColor : Color.black);
                    r.SetPropertyBlock(m_Mpb);
                }
            }
        }

        static void UpdateWheelVisual(WheelCollider col, Transform mesh, Quaternion restOffset)
        {
            if (col == null || mesh == null) return;
            col.GetWorldPose(out Vector3 pos, out Quaternion rot);
            mesh.SetPositionAndRotation(pos, rot * restOffset);
        }
    }
}
