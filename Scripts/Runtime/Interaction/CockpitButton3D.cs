using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VRRacing
{
    /// <summary>Nút bấm trong buồng lái (khởi động / kích hoạt Nitro) tương tác bằng tay VR hoặc Poke.</summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class CockpitButton3D : MonoBehaviour
    {
        public enum ButtonAction { ActivateBoost, ToggleEngine, ExitCar }

        public ButtonAction action = ButtonAction.ActivateBoost;
        public CarController car;
        public VehicleEntryExit entryExit;

        Vector3 m_RestLocalPos;
        float m_PressAnim;

        void Awake()
        {
            m_RestLocalPos = transform.localPosition;
            var simple = GetComponent<XRSimpleInteractable>();
            simple.selectEntered.AddListener(_ => Trigger());
            simple.activated.AddListener(_ => Trigger());
        }

        public void Trigger()
        {
            m_PressAnim = 1f;
            ProceduralSfx.PlayAt(ProceduralSfx.Click, transform.position, 0.8f);
            Haptics.Both(0.25f, 0.05f);

            switch (action)
            {
                case ButtonAction.ActivateBoost:
                    if (car != null) car.TryActivateBoost();
                    break;
                case ButtonAction.ToggleEngine:
                    if (car != null) car.engineRunning = !car.engineRunning;
                    break;
                case ButtonAction.ExitCar:
                    if (entryExit != null) entryExit.Exit();
                    break;
            }
        }

        void Update()
        {
            if (m_PressAnim > 0f)
                m_PressAnim = Mathf.Max(0f, m_PressAnim - Time.deltaTime * 6f);
            transform.localPosition = m_RestLocalPos - Vector3.forward * (m_PressAnim * 0.012f);
        }
    }
}
