using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.TestTools;

namespace UnityRFramework.Editor.Tests
{
    /// <summary>验证依赖顺序、版本固定、安装授权及缺失生成代码保护，不改写项目插件。</summary>
    public sealed class FrameworkSamplesInstallerTests
    {
        private FrameworkSampleCatalog catalog;

        [SetUp]
        public void SetUp()
        {
            string script = AssetDatabase.FindAssets("FrameworkSampleCatalog t:MonoScript")
                .Select(AssetDatabase.GUIDToAssetPath).Single();
            catalog = FrameworkSampleCatalog.Load(Path.Combine(Path.GetDirectoryName(script), "FrameworkSamples.json"));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void DevelopmentSource_UsesRepositoryLayoutInsteadOfProjectNameOrImportedSamples(bool development)
        {
            string root = Path.Combine(Path.GetTempPath(), "FrameworkSamplesTests", Guid.NewGuid().ToString("N"));
            string catalogPath = Path.Combine(root, "Scripts", "Editor", "FrameworkSamples.json");
            try
            {
                Directory.CreateDirectory(Path.Combine(root, "Samples"));
                Directory.CreateDirectory(Path.Combine(root, "Samples~"));
                if (development)
                {
                    Directory.CreateDirectory(Path.Combine(root, "Tools~"));
                    File.WriteAllText(Path.Combine(root, "Tools~", "SamplesPackage.json"), "{}");
                }
                Assert.That(FrameworkSampleCatalog.GetDevelopmentSamplesRoot(catalogPath),
                    Is.EqualTo(development ? Path.Combine(root, "Samples") : null));
                if (development)
                    Assert.Throws<InvalidOperationException>(() => FrameworkSamplesInstaller.Start(
                        catalogPath, new[] { "Sample.Demo" }, true, true));
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        [Test]
        public void EverySample_HasDescriptionBeforeSamplesPackageIsInstalled()
        {
            foreach (var sample in catalog.samples)
                Assert.That(string.IsNullOrWhiteSpace(sample.description), Is.False, sample.name);
        }

        [Test]
        public void HybridClrDemo_ResolvesOnlyRequiredPackagesAndSamplesInOrder()
        {
            var plan = catalog.Resolve(new[] { "Expansion.HybridCLR.Demo", "Expansion.HybridCLR" });
            CollectionAssert.AreEqual(new[] { "Sample.Demo", "Expansion.YooAsset", "Expansion.UniTask",
                "Expansion.YooAsset.Demo", "Expansion.HybridCLR", "Expansion.HybridCLR.Demo" }, plan.Select(s => s.name));
            CollectionAssert.AreEquivalent(new[] { "com.tuyoogame.yooasset", "com.cysharp.unitask", "com.code-philosophy.hybridclr" },
                catalog.GetPackages(plan).Select(p => p.name));
            Assert.That(catalog.GetPackages(plan).Single(p => p.name.EndsWith("hybridclr")).version, Is.EqualTo("10.0.0"));
        }

        [Test]
        public void ObfuzPlayer_InstallsNoHybridClrAndJointExtensionResolvesBoth()
        {
            var ordinary = catalog.Resolve(new[] { "Expansion.Obfuz" });
            CollectionAssert.AreEqual(new[] { "Expansion.Obfuz" }, ordinary.Select(s => s.name));
            CollectionAssert.AreEqual(new[] { "com.code-philosophy.obfuz" }, catalog.GetPackages(ordinary).Select(p => p.name));
            var joint = catalog.Resolve(new[] { "Expansion.Obfuz.HybridCLR" });
            CollectionAssert.AreEqual(new[] { "Expansion.Obfuz", "Expansion.HybridCLR", "Expansion.Obfuz.HybridCLR" }, joint.Select(s => s.name));
            CollectionAssert.AreEquivalent(new[] { "com.code-philosophy.obfuz", "com.code-philosophy.hybridclr", "com.code-philosophy.obfuz4hybridclr" }, catalog.GetPackages(joint).Select(p => p.name));
            var plugins = catalog.GetPackages(joint).ToDictionary(p => p.name);
            Assert.That(plugins["com.code-philosophy.obfuz"].version, Is.EqualTo("4.0.0"));
            var bridge = plugins["com.code-philosophy.obfuz4hybridclr"];
            Assert.That(bridge.version, Is.EqualTo("4.0.0"));
            StringAssert.EndsWith("#2fd1dd59392ce48c0064d0d8036a41e018771fcb", bridge.url);
        }

        [Test]
        public void CoreSample_DoesNotInstallThirdPartyPackages()
        {
            Assert.That(catalog.GetPackages(catalog.Resolve(new[] { "Sample.Demo" })), Is.Empty);
            Assert.That(catalog.GetPackages(catalog.Resolve(new[] { "Expansion.UI.Demo" })), Is.Empty);
            var tools = catalog.Resolve(new[] { "Sample.Utilities", "Sample.Security" });
            Assert.That(tools.Length, Is.EqualTo(2));
            Assert.That(catalog.GetPackages(tools), Is.Empty);
        }

        [TestCase("StorageAcceptanceSceneGenerator", "Sample.Storage")]
        [TestCase("SecurityAcceptanceSceneGenerator", "Sample.Security")]
        [TestCase("UIAcceptanceSceneGenerator", "Sample.UI")]
        [TestCase("UIInteractionAcceptanceSceneGenerator", "Expansion.UI.Demo")]
        public void SampleGenerators_ResolveTheImportedFolderAndEntryPrefab(string generator, string sample)
        {
            var assets = SampleSceneAssets.Resolve(generator);
            StringAssert.EndsWith("/" + sample, assets.Root);
            Assert.IsTrue(AssetDatabase.IsValidFolder(assets.Root));
            Assert.IsTrue(PrefabUtility.IsPartOfPrefabAsset(assets.FrameworkPrefab));
            Assert.AreEqual("UnityRFramework", assets.FrameworkPrefab.name);
            Assert.Throws<ArgumentException>(() => assets.EnsureFolder("../Outside"));
        }

        [Test]
        public void PackageVersion_OnlyRequiresMatchingVersion()
        {
            var dependency = catalog.packages.Single(p => p.name == "com.code-philosophy.hybridclr");
            Assert.That(dependency.Matches("10.0.0"), Is.True);
            Assert.That(dependency.Matches("8.13.0"), Is.False);
            Assert.That(dependency.Matches("9.0.3"), Is.False);
            Assert.That(dependency.Matches(null), Is.False);
        }

        [Test]
        public void Changes_NeedApprovalAndNeverOverwriteLocalSourcesOrRetryFailedVersion()
        {
            var dependency = catalog.packages[0];
            var changes = new[] { dependency };
            Assert.Throws<InvalidOperationException>(() => FrameworkSamplesInstaller.ValidateChanges(changes,
                Array.Empty<string>(), false, _ => null));
            foreach (var source in new[] { PackageSource.Local, PackageSource.Embedded })
                Assert.Throws<InvalidOperationException>(() => FrameworkSamplesInstaller.ValidateChanges(changes,
                    new[] { dependency.url }, false, _ => source));
            Assert.Throws<InvalidOperationException>(() => FrameworkSamplesInstaller.ValidateChanges(changes,
                new[] { dependency.url }, true, _ => PackageSource.Git));
            Assert.DoesNotThrow(() => FrameworkSamplesInstaller.ValidateChanges(changes,
                new[] { dependency.url }, false, _ => PackageSource.Git));
        }

        [Test]
        public void MigrationRequiresUpdatingAnExistingBridgeWithBothPlugins()
        {
            foreach (string name in new[] { "Expansion.HybridCLR", "Expansion.Obfuz" })
                Assert.Throws<InvalidOperationException>(() =>
                    FrameworkSamplesInstaller.CheckLegacyImports(null, new[] { name }, false, true));
            var joint = catalog.Resolve(new[] { "Expansion.Obfuz.HybridCLR" });
            Assert.DoesNotThrow(() =>
                FrameworkSamplesInstaller.CheckLegacyImports(null, joint.Select(s => s.name), false, true));
        }

        [TestCase("Sample.Camera", "Sample.Utilities", true)]
        [TestCase("Sample.Messenger", "Sample.Utilities", true)]
        [TestCase("Expansion.Platform.Windows", "Sample.Utilities", true)]
        [TestCase("Expansion.HybridCLR", "Expansion.HybridCLR", false)]
        [TestCase("Expansion.HybridCLR.Demo", "Expansion.HybridCLR", false)]
        [TestCase("Expansion.Obfuz.HybridCLR", "Expansion.HybridCLR", false)]
        [TestCase("Expansion.Obfuz", "Expansion.Obfuz", false)]
        public void MigrationStopsBeforeCompilingIncompatibleSources(string oldName, string requested, bool import)
        {
            string root = Path.Combine(Path.GetTempPath(), "UrfMigration-" + Guid.NewGuid().ToString("N"));
            string old = Path.Combine(root, "1.12.3", oldName, "Scripts");
            string path = Path.Combine(old, "User.cs");
            try
            {
                Directory.CreateDirectory(old);
                File.WriteAllText(path, "custom");
                var error = Assert.Throws<InvalidOperationException>(() =>
                    FrameworkSamplesInstaller.CheckLegacyImports(root, new[] { requested }, import, false));
                StringAssert.Contains(oldName, error.Message);
                Assert.AreEqual("custom", File.ReadAllText(path));
                FrameworkSamplesInstaller.CheckLegacyImports(root, new[] { "Sample.Demo" }, true, false);
                File.Delete(path);
                string current = Path.Combine(root, "2.0.0", requested);
                Directory.CreateDirectory(current);
                File.WriteAllText(Path.Combine(current, "New.cs"), "");
                FrameworkSamplesInstaller.CheckLegacyImports(root, new[] { requested }, import, false);
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        [Test]
        public void Resolve_RejectsMissingAndCircularDependencies()
        {
            Assert.Throws<InvalidDataException>(() => catalog.Resolve(new[] { "unknown" }));
            var broken = new FrameworkSampleCatalog
            {
                frameworkVersion = "test", packages = Array.Empty<FrameworkPackageDependency>(),
                samples = new[] { new FrameworkSampleDefinition { name = "a", dependencies = new[] { "b" } },
                    new FrameworkSampleDefinition { name = "b", dependencies = new[] { "a" } } }
            };
            Assert.Throws<InvalidDataException>(() => broken.Validate());
        }

        [Test]
        public void ResumedPlan_DoesNotExpandApprovedImportsAfterCatalogChanges()
        {
            var plan = catalog.Resolve(new[] { "Expansion.HybridCLR.Demo" });
            string[] names = plan.Select(s => s.name).ToArray();
            Assert.DoesNotThrow(() => FrameworkSamplesInstaller.ValidatePlan(catalog.frameworkVersion,
                catalog.frameworkVersion, catalog.samplesVersion, catalog.samplesVersion, names, plan));
            Assert.Throws<InvalidOperationException>(() => FrameworkSamplesInstaller.ValidatePlan("old",
                catalog.frameworkVersion, catalog.samplesVersion, catalog.samplesVersion, names, plan));
            Assert.Throws<InvalidOperationException>(() => FrameworkSamplesInstaller.ValidatePlan(catalog.frameworkVersion,
                catalog.frameworkVersion, "old", catalog.samplesVersion, names, plan));
            Assert.Throws<InvalidOperationException>(() => FrameworkSamplesInstaller.ValidatePlan(catalog.frameworkVersion,
                catalog.frameworkVersion, catalog.samplesVersion, catalog.samplesVersion, names.Take(1).ToArray(), plan));
        }

        [Test]
        public void SamplesVersion_IsIndependentAndSupportsNewerCompatibleCore()
        {
            Assert.That(catalog.samplesVersion, Is.Not.EqualTo(string.Empty));
            Assert.That(FrameworkSampleCatalog.IsVersionAtLeast(catalog.frameworkVersion, catalog.samplesMinimumFrameworkVersion), Is.True);
            Assert.That(FrameworkSampleCatalog.IsVersionAtLeast("1.13.6", "1.13.5"), Is.True);
            Assert.That(FrameworkSampleCatalog.IsVersionAtLeast("1.13.4", catalog.samplesMinimumFrameworkVersion), Is.False);
        }

        [Test]
        public void NonUpmPrerequisites_BlockImportUntilMatchingAssemblyOrGeneratedTypeExists()
        {
            var r3 = catalog.samples.Single(s => s.name == "Expansion.R3");
            Assert.That(FrameworkSampleCatalog.GetPrerequisiteError(r3, _ => null, _ => false), Is.Not.Null);
            Assert.That(FrameworkSampleCatalog.GetPrerequisiteError(r3, _ => "2.0.0.0", _ => false), Is.Not.Null);
            Assert.That(FrameworkSampleCatalog.GetPrerequisiteError(r3, _ => "1.3.1.0", _ => false), Is.Null);
            var obfuz = catalog.samples.Single(s => s.name == "Expansion.Obfuz");
            Assert.That(FrameworkSampleCatalog.GetPrerequisiteError(obfuz, _ => null, _ => false), Is.Not.Null);
            Assert.That(FrameworkSampleCatalog.GetPrerequisiteError(obfuz, _ => null, _ => true), Is.Null);
        }

        [Test]
        public void SamplesUrl_PinsSamplesTagInsteadOfVersionBranchOrLatestMain()
        {
            Assert.That(SamplesPackageInstaller.GetSamplesUrl("1.12.3"),
                Is.EqualTo("https://github.com/relly-sc/UnityRFramework-Samples.git#1.12.3"));
            Assert.Throws<ArgumentException>(() => SamplesPackageInstaller.GetSamplesUrl(" "));
        }

        [Test]
        public void ReimportIncludesOnlySelectedAndMissingSamples()
        {
            Assert.IsTrue(FrameworkSamplesInstaller.ShouldImport(true, true, true));
            Assert.IsFalse(FrameworkSamplesInstaller.ShouldImport(false, true, true));
            Assert.IsTrue(FrameworkSamplesInstaller.ShouldImport(false, true, false));
            Assert.IsFalse(FrameworkSamplesInstaller.ShouldImport(true, false, true));
        }

        [Test]
        public void PreviousImport_RequiresExplicitOverwriteAndDoesNotDeleteUserFiles()
        {
            string root = Path.Combine(Path.GetTempPath(), "FrameworkSamplesTests", Guid.NewGuid().ToString("N"));
            string previous = Path.Combine(root, "1.10.0", "Expansion.UI");
            string current = Path.Combine(root, "1.11.0", "Expansion.UI");
            try
            {
                Directory.CreateDirectory(previous);
                string userFile = Path.Combine(previous, "User.cs");
                File.WriteAllText(userFile, "user-owned");
                Assert.Throws<InvalidOperationException>(() => FrameworkSamplesInstaller.EnsureNoPreviousImports(current));
                Assert.That(File.ReadAllText(userFile), Is.EqualTo("user-owned"));
                Assert.DoesNotThrow(() => FrameworkSamplesInstaller.EnsureNoPreviousImports(previous));
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        [Test]
        public void ImportedVersions_KeepOldImportsAcrossPackageUpdatesAndSortNumerically()
        {
            string root = Path.Combine(Path.GetTempPath(), "FrameworkSamplesTests", Guid.NewGuid().ToString("N"));
            try
            {
                Assert.That(FrameworkSamplesInstaller.GetImportedVersions(root), Is.Empty);
                string old = Path.Combine(root, "1.12.2", "Expansion.UI");
                Directory.CreateDirectory(old);
                File.WriteAllText(Path.Combine(old, "User.cs"), "user-owned");
                Directory.CreateDirectory(Path.Combine(root, "1.12.10", "Expansion.UI"));
                Directory.CreateDirectory(Path.Combine(root, "1.12.10", "Sample.Demo"));
                Directory.CreateDirectory(Path.Combine(root, "backup", "Expansion.UI"));
                var imported = FrameworkSamplesInstaller.GetImportedVersions(root);
                CollectionAssert.AreEqual(new[] { "1.12.10", "1.12.2" }, imported["Expansion.UI"]);
                CollectionAssert.AreEqual(new[] { "1.12.10" }, imported["Sample.Demo"]);
                Assert.That(imported.ContainsKey("Sample.UI"), Is.False);
                Directory.Delete(Path.Combine(root, "1.12.10"), true);
                CollectionAssert.AreEqual(new[] { "1.12.2" },
                    FrameworkSamplesInstaller.GetImportedVersions(root)["Expansion.UI"]);
                Assert.That(File.ReadAllText(Path.Combine(old, "User.cs")), Is.EqualTo("user-owned"));
                Assert.Throws<InvalidOperationException>(() => FrameworkSamplesInstaller.EnsureNoPreviousImports(
                    Path.Combine(root, "1.12.3", "Expansion.UI")));
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        [TestCase("", "1.12.3", "未导入")]
        [TestCase("1.12.3", "1.12.3", "已导入 1.12.3（与推荐版本一致）")]
        [TestCase("1.12.2", "1.12.3", "已导入 1.12.2（旧版，可更新至 1.12.3）")]
        [TestCase("1.12.3", "1.12.2", "已导入 1.12.3（与推荐版本 1.12.2 不同）")]
        [TestCase("1.12.3,1.12.2", "1.12.3", "已导入 1.12.3、1.12.2（多个版本，请检查重复脚本）")]
        public void ImportStatus_ShowsInstalledVersionsInsteadOfCallingOldImportsMissing(
            string versions, string availableVersion, string expected)
        {
            Assert.That(FrameworkSamplesWindow.GetImportStatus(
                versions.Length == 0 ? Array.Empty<string>() : versions.Split(','), availableVersion), Is.EqualTo(expected));
        }

        [UnityTest]
        public IEnumerator Window_RepaintsAtSmallAndLargeSizesWithoutGuiErrors()
        {
            var window = ScriptableObject.CreateInstance<FrameworkSamplesWindow>();
            try
            {
                window.titleContent = new GUIContent("扩展与示例");
                window.Show();
                window.Focus();
                var sourceField = typeof(FrameworkSamplesWindow).GetField("developmentSamplesRoot", BindingFlags.Instance | BindingFlags.NonPublic);
                foreach (string sourceRoot in new[] { (string)sourceField.GetValue(window), null }.Distinct())
                foreach (var view in new[] { (width: 480, height: 360, scroll: 0), (width: 960, height: 680, scroll: 0),
                    (width: 480, height: 360, scroll: 650) })
                {
                    sourceField.SetValue(window, sourceRoot);
                    if (sourceRoot == null)
                    {
                        string packageName = UnityEditor.PackageManager.PackageInfo.FindForPackageName(
                            FrameworkSampleCatalog.SamplesPackage)?.displayName ?? "UnityRFramework Samples";
                        typeof(FrameworkSamplesWindow).GetField("importedSamplesRoot", BindingFlags.Instance | BindingFlags.NonPublic)
                            .SetValue(window, Path.Combine(Application.dataPath, "Samples", packageName));
                        typeof(FrameworkSamplesWindow).GetField("importedVersions", BindingFlags.Instance | BindingFlags.NonPublic)
                            .SetValue(window, new System.Collections.Generic.Dictionary<string, string[]>
                            {
                                ["Sample.Demo"] = new[] { catalog.samplesVersion },
                                ["Expansion.UI"] = new[] { "1.12.2" },
                                ["Sample.Download"] = new[] { catalog.samplesVersion, "1.12.2" }
                            });
                    }
                    window.position = new Rect(80, 80, view.width, view.height);
                    typeof(FrameworkSamplesWindow).GetField("scroll", BindingFlags.Instance | BindingFlags.NonPublic)
                        .SetValue(window, new Vector2(0, view.scroll));
                    window.Repaint();
                    yield return null;
                    yield return null;
                    LogAssert.NoUnexpectedReceived();
                    if (Application.isBatchMode) continue;
                    var image = new Texture2D(view.width, view.height, TextureFormat.RGB24, false);
                    try
                    {
                        image.SetPixels(UnityEditorInternal.InternalEditorUtility.ReadScreenPixel(
                            window.position.position, image.width, image.height));
                        image.Apply();
                        string path = Path.Combine(Directory.GetParent(Application.dataPath).FullName,
                            "Temp", $"扩展安装窗口-{(sourceRoot == null ? "消费级" : "开发")}-{image.width}-{view.scroll}.png");
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        File.WriteAllBytes(path, image.EncodeToPNG());
                    }
                    finally { UnityEngine.Object.DestroyImmediate(image); }
                }
            }
            finally { window.Close(); }
        }
    }
}
