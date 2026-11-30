using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Handyman.Samples
{
    // The game's side of the integration: loads the starter house, hands control between Build mode and
    // walking, and saves the layout to disk (F5 save, F9 load).
    public sealed class FurnishedHouseDemo : MonoBehaviour
    {
        public BuildModeController builder;
        public TextAsset starterLayout;
        public SampleWalker walker;
        public SampleFollowCamera followCamera;

        string SavePath => Path.Combine(Application.persistentDataPath, "handyman-layout.json");

        void Awake()
        {
            builder.Entered += () => SetWalking(false);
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
            if (k == null) return;
            if (k.f5Key.wasPressedThisFrame)
            {
                File.WriteAllText(SavePath, builder.View.Save());
                Debug.Log($"Saved layout to {SavePath}");
            }
            if (k.f9Key.wasPressedThisFrame && File.Exists(SavePath))
            {
                builder.View.Load(File.ReadAllText(SavePath));
                Debug.Log($"Loaded layout from {SavePath}");
            }
        }
    }
}
