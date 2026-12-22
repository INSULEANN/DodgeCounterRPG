using System.IO;
using System.Linq;
using System.Xml;
using Unity.Notifications;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.InputSystem;

namespace DodgeCounter.EditorTools
{
    /// <summary>
    /// Declares what the step counters, GPS and rune:// log-in links need (see IosPedometerSource, PhoneActivitySource and AccountService) whenever a phone build is made, so nobody
    /// has to remember the settings. Never run in a real phone build yet: check the result in the first one.
    /// </summary>
    public class MobileSensorBuildSettings : IPreprocessBuildWithReport, IPostGenerateGradleAndroidProject
    {
        private const string AndroidNs = "http://schemas.android.com/apk/res/android";
        private const string MotionText = "Counts your steps while you run, to earn rewards in the game.";
        private const string LocationText = "Measures how far you run. Your route is not saved.";

        private const string LinkScheme = "rune";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            // Android forgets waiting reminders when it restarts, unless told to put them back.
            if (report.summary.platform == BuildTarget.Android) NotificationSettings.AndroidSettings.RescheduleOnDeviceRestart = true;
            if (report.summary.platform != BuildTarget.iOS) return;
            // The game asks itself, after the first reward (ReminderService). The package would ask at launch.
            NotificationSettings.iOSSettings.RequestAuthorizationOnAppLaunch = false;
            if (System.Array.IndexOf(PlayerSettings.iOS.iOSUrlSchemes, LinkScheme) < 0)
                PlayerSettings.iOS.iOSUrlSchemes = PlayerSettings.iOS.iOSUrlSchemes.Append(LinkScheme).ToArray();
            // The Input System writes this one into Info.plist after the build.
            InputSystem.settings.iOS.motionUsage.enabled = true;
            if (string.IsNullOrEmpty(InputSystem.settings.iOS.motionUsage.usageDescription))
                InputSystem.settings.iOS.motionUsage.usageDescription = MotionText;
            if (string.IsNullOrEmpty(PlayerSettings.iOS.locationUsageDescription))
                PlayerSettings.iOS.locationUsageDescription = LocationText;
        }

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string file = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            var doc = new XmlDocument();
            doc.Load(file);
            AddPermission(doc, "android.permission.ACTIVITY_RECOGNITION");
            AddPermission(doc, "android.permission.ACCESS_COARSE_LOCATION"); // Android 12+ ignores a request for FINE alone
            AddPermission(doc, "android.permission.ACCESS_FINE_LOCATION");
            AddLink(doc, LinkScheme);
            doc.Save(file);
        }

        /// <summary>Lets scheme:// links open the game, once.</summary>
        public static void AddLink(XmlDocument manifest, string scheme)
        {
            foreach (XmlElement e in manifest.GetElementsByTagName("data"))
                if (e.GetAttribute("scheme", AndroidNs) == scheme) return;
            foreach (XmlElement category in manifest.GetElementsByTagName("category"))
            {
                if (category.GetAttribute("name", AndroidNs) != "android.intent.category.LAUNCHER") continue;
                var filter = manifest.CreateElement("intent-filter");
                Add(filter, "action", "name", "android.intent.action.VIEW");
                Add(filter, "category", "name", "android.intent.category.DEFAULT");
                Add(filter, "category", "name", "android.intent.category.BROWSABLE");
                Add(filter, "data", "scheme", scheme);
                category.ParentNode.ParentNode.AppendChild(filter);
                return;
            }
        }

        private static void Add(XmlElement parent, string element, string attribute, string value)
        {
            var e = parent.OwnerDocument.CreateElement(element);
            e.SetAttribute(attribute, AndroidNs, value);
            parent.AppendChild(e);
        }

        /// <summary>Adds the permission once.</summary>
        public static void AddPermission(XmlDocument manifest, string permission)
        {
            foreach (XmlElement e in manifest.DocumentElement.GetElementsByTagName("uses-permission"))
                if (e.GetAttribute("name", AndroidNs) == permission) return;
            var added = manifest.CreateElement("uses-permission");
            added.SetAttribute("name", AndroidNs, permission);
            manifest.DocumentElement.AppendChild(added);
        }
    }
}
