using TMPro;
using UnityEngine;

namespace VRRacing
{
    /// <summary>
    /// NPC kỹ thuật viên / cổ động viên ở Pit Lane: quay đầu/thân nhẹ nhìn theo người chơi,
    /// vẫy tay chào và hiển thị hướng dẫn tương tác khi người chơi lại gần.
    /// </summary>
    public class PitCrewNPC : MonoBehaviour
    {
        [Header("Parts (Tự gán nếu dựng bằng code hoặc kéo tay)")]
        public Transform headTransform;
        public Transform rightArmTransform;
        public Transform leftArmTransform;
        public TMP_Text dialogText;
        public GameObject dialogBubble;

        [Header("Behavior")]
        public float greetDistance = 7f;
        public float turnSpeed = 4f;
        public bool alwaysCheer = false;
        public float wavePhaseOffset = 0f;

        [TextArea] public string idleGreeting = "Chào tay đua! Lại gần mở cửa xe (Grab / O) rồi ngồi vào ghế lái (Click / F)!";
        [TextArea] public string racingMessage = "Đang trên đường đua! Chúc bạn về nhất!";

        Transform m_TargetPlayer;
        Quaternion m_HeadBaseRot;
        Quaternion m_RightArmBaseRot;
        bool m_Init;

        void Start()
        {
            if (headTransform != null) m_HeadBaseRot = headTransform.localRotation;
            if (rightArmTransform != null) m_RightArmBaseRot = rightArmTransform.localRotation;
            m_Init = true;

            var pc = FindAnyObjectByType<PlayerCharacterController>();
            if (pc != null) m_TargetPlayer = pc.transform;
            else if (Camera.main != null) m_TargetPlayer = Camera.main.transform;
        }

        void Update()
        {
            if (!m_Init || m_TargetPlayer == null) return;

            Vector3 toPlayer = m_TargetPlayer.position - transform.position;
            float dist = toPlayer.magnitude;
            bool close = dist <= greetDistance;

            // Quay nhẹ thân NPC về phía người chơi khi đứng gần
            if (close)
            {
                Vector3 flatDir = new Vector3(toPlayer.x, 0f, toPlayer.z);
                if (flatDir.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(flatDir.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * turnSpeed);
                }
            }

            // Vẫy tay phải khi người chơi ở gần (hoặc luôn cổ vũ)
            if (rightArmTransform != null)
            {
                if (alwaysCheer || (close && VehicleEntryExit.ActiveVehicle == null))
                {
                    float wave = Mathf.Sin((Time.time + wavePhaseOffset) * 6.5f) * 26f;
                    rightArmTransform.localRotation = m_RightArmBaseRot * Quaternion.Euler(-135f, 0f, wave);
                }
                else
                {
                    rightArmTransform.localRotation = Quaternion.Slerp(
                        rightArmTransform.localRotation, m_RightArmBaseRot, Time.deltaTime * 5f);
                }
            }

            // Hơi ngẩng đầu nhìn người chơi
            if (headTransform != null)
            {
                float nod = close ? Mathf.Sin(Time.time * 2f) * 4f : 0f;
                headTransform.localRotation = m_HeadBaseRot * Quaternion.Euler(nod, 0f, 0f);
            }

            if (dialogBubble != null)
            {
                dialogBubble.SetActive(dist <= greetDistance + 4f);
                if (dialogBubble.activeSelf)
                {
                    Transform camT = Camera.main != null ? Camera.main.transform : m_TargetPlayer;
                Vector3 look = camT.position - dialogBubble.transform.position;
                    look.y = 0f;
                    if (look.sqrMagnitude > 0.001f)
                        dialogBubble.transform.rotation = Quaternion.LookRotation(-look.normalized, Vector3.up);
                }
            }

            if (dialogText != null)
                dialogText.text = VehicleEntryExit.ActiveVehicle != null ? racingMessage : idleGreeting;
        }
    }
}
