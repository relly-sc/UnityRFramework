using System;
using System.IO;
using NUnit.Framework;
using RFramework;
using UnityEditor;
using UnityEngine;

namespace UnityRFramework.Editor.Tests
{
    public sealed class HybridCLRMigrationTests
    {
        [Test]
        public void NewProfileHasEditableAotDefaults()
        {
            var config = ScriptableObject.CreateInstance<HybridClrBuildConfiguration>();
            try
            {
                CollectionAssert.AreEqual(new[] { "mscorlib", "System", "System.Core" }, config.PatchAotAssemblies);
                HybridCLRArtifactBuilder.ValidateAssemblyNames(config.PatchAotAssemblies, "AOT");
            }
            finally { UnityEngine.Object.DestroyImmediate(config); }
        }

        [TestCase("")]
        [TestCase("../other")]
        [TestCase("System.dll")]
        [TestCase("system")]
        public void RejectsInvalidOrDuplicateAssemblyNames(string invalid)
        {
            Assert.Throws<RFrameworkException>(() =>
                HybridCLRArtifactBuilder.ValidateAssemblyNames(new[] { "System", invalid }, "AOT"));
        }

        [Test]
        public void StagingRequiresAnAssetsSubdirectory()
        {
            foreach (var path in new[] { null, "", "Assets", "Assets/", "Assets/.", "Assets/../Other",
                "Assets/HotUpdate/.. /Other", @"Assets\..\Other", "Assets//Other", "Packages/HotUpdate" })
                Assert.Throws<RFrameworkException>(() => HybridCLRArtifactBuilder.ValidateAssetOutputRoot(path), path);
            HybridCLRArtifactBuilder.ValidateAssetOutputRoot("Assets/Samples/UnityRFramework Samples/2.0.0/HotUpdate/");
        }

        [Test]
        public void TemporaryStripBuildIsNotAPlayerBaseline()
        {
            const string root = "Temp/HybridCLR/StrippedAOTDllsTempProj";
            Assert.IsTrue(HybridCLRPlayerBaselinePostprocessor.IsTemporaryStripBuild(root + "/Android"));
            Assert.IsTrue(HybridCLRPlayerBaselinePostprocessor.IsTemporaryStripBuild(
                Path.GetFullPath(root + "/StandaloneWindows64/Demo.exe")));
            Assert.IsFalse(HybridCLRPlayerBaselinePostprocessor.IsTemporaryStripBuild(root + "Demo/App.exe"));
        }

        [Test]
        public void BaselineChecksSelectedAssembliesAndRejectsAnOlderToolchain()
        {
            var target = BuildTarget.StandaloneWindows64;
            string root = Path.Combine(Path.GetTempPath(), "UrfAot-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                string marker = Path.Combine(root, "baseline.json");
                string dll = Path.Combine(root, "Game.dll");
                File.WriteAllText(dll, "abc");
                File.WriteAllText(Path.Combine(root, "Other.dll"), "other");
                HybridCLRPlayerBaseline.Capture(target, "Player.exe", root, marker);
                var selected = new[] { "Game" };
                File.Delete(Path.Combine(root, "Other.dll"));
                HybridCLRPlayerBaseline.Validate(target, selected, root, marker);
                Assert.Throws<RFrameworkException>(() =>
                    HybridCLRPlayerBaseline.Validate(target, new[] { "Missing" }, root, marker));
                File.WriteAllText(dll, "xyz");
                Assert.Throws<RFrameworkException>(() => HybridCLRPlayerBaseline.Validate(target, selected, root, marker));
                File.WriteAllText(dll, "abc");
                var data = JsonUtility.FromJson<HybridCLRPlayerBaselineData>(File.ReadAllText(marker));
                Assert.AreEqual("10.0.0", data.hybridClrVersion);
                data.hybridClrVersion = "9.2.1";
                File.WriteAllText(marker, JsonUtility.ToJson(data));
                Assert.Throws<RFrameworkException>(() => HybridCLRPlayerBaseline.Validate(target, selected, root, marker));
            }
            finally { Directory.Delete(root, true); }
        }
    }
}
