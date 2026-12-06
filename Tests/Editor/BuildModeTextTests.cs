using NUnit.Framework;
using UnityEngine;

namespace Handyman.Tests
{
    public class BuildModeTextTests
    {
        [Test]
        public void MeasurementsUseTheTemplates()
        {
            var t = new BuildModeText { length = "{0:0} metres", lengthAndAngle = "{0:0} metres at {1:0} degrees" };
            Assert.AreEqual("3 metres", t.Measure(new Measurement(Vector3.zero, 3)));
            Assert.AreEqual("3 metres at 90 degrees", t.Measure(new Measurement(Vector3.zero, 3, 90)));
        }

        [Test]
        public void MissingToolNamesFallBackToEnglish()
        {
            var t = new BuildModeText { tools = new[] { "Seç" } };
            Assert.AreEqual("Seç", t.Tool(BuildTool.Select));
            Assert.AreEqual("Wall", t.Tool(BuildTool.Wall));
            Assert.AreEqual("Road", t.Tool(BuildTool.Road));
        }

        [Test]
        public void HelpEndsWithTheCameraLine()
        {
            var t = new BuildModeText { doorHelp = "Kapı", cameraHelp = "Kamera" };
            Assert.AreEqual("Kapı\nKamera", t.Help(BuildTool.Door));
        }
    }
}
