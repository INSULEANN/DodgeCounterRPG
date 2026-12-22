using DodgeCounter.Bootstrap;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DodgeCounter.Tests
{
    public class SceneSetupTests
    {
        [Test]
        public void CombatScene_StartsWithTheRpgScreens()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Combat.unity", OpenSceneMode.Single);
            var boot = Object.FindAnyObjectByType<GameBootstrap>();
            Assert.IsNotNull(boot, scene.path);
            Assert.IsNotNull(boot.content, "GameContent is not assigned");
            Assert.IsTrue(boot.enableMeta, "Enable Meta is off: the game would skip character creation and camp");
        }
    }
}
