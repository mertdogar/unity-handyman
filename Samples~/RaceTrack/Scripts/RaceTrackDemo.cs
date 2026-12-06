using UnityEngine;
using UnityEngine.InputSystem;

namespace Handyman.Samples.RaceTrack
{
    // The game's side of the integration: loads the starter track and hands control between Build mode, walking and
    // driving. E gets in the nearest vehicle within reach, sitting the walker in its seat, and out again; entering
    // Build mode gets out first.
    public sealed class RaceTrackDemo : MonoBehaviour
    {
        public BuildModeController builder;
        public TextAsset starterLayout;
        public SampleWalker walker;
        public SampleFollowCamera followCamera;
        public float reach = 4;

        public PlayerDriver Driving { get; private set; }

        void Awake()
        {
            builder.Entered += () =>
            {
                GetOut();
                SetWalking(false);
            };
            builder.Exited += () => SetWalking(true);
        }

        void Start()
        {
            if (starterLayout) builder.View.Load(starterLayout.text);
            SetWalking(!builder.Active);
        }

        void SetWalking(bool on)
        {
            walker.enabled = on;
            followCamera.enabled = on;
        }

        void Update()
        {
            var k = Keyboard.current;
            if (k == null || builder.Active || !k.eKey.wasPressedThisFrame) return;
            if (Driving) GetOut();
            else GetIn();
        }

        public void GetIn()
        {
            float best = reach;
            foreach (var d in builder.View.GetComponentsInChildren<PlayerDriver>())
            {
                float distance = Vector3.Distance(d.transform.position, walker.transform.position);
                if (distance < best) { best = distance; Driving = d; }
            }
            if (!Driving) return;
            Driving.enabled = true;
            var seat = Driving.transform.Find("Seat");
            walker.Sit(seat ? seat : Driving.transform);
            followCamera.target = Driving.transform;
            followCamera.chase = true;
        }

        public void GetOut()
        {
            if (!Driving) return;
            Driving.enabled = false;
            walker.Stand(Driving.transform.position - Driving.transform.right * 1.5f + Vector3.up * 0.5f);
            followCamera.target = walker.transform;
            followCamera.chase = false;
            Driving = null;
        }
    }
}
