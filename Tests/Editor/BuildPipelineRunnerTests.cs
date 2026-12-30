using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace UnityRFramework.Editor.Tests
{
    /// <summary>
    /// 阶段 4 可恢复构建流水线内核测试。
    /// 使用独立任务目录与模拟步骤，不执行真实 Player 构建。写盘测试在结束时还原设置。
    /// </summary>
    public class BuildPipelineRunnerTests
    {
        /// <summary>临时持久化根目录。</summary>
        private string tempRoot;

        /// <summary>测试用最小 Profile。</summary>
        private UnityRFrameworkBuildProfile profile;

        /// <summary>
        /// 每个用例前的初始化：创建临时目录与内存 Profile。
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            tempRoot = Path.Combine(
                Path.GetTempPath(),
                "URFBuildPipelineTests_" + Guid.NewGuid().ToString("N"));
            profile = ScriptableObject.CreateInstance<UnityRFrameworkBuildProfile>();
            profile.name = "TestProfile";
            profile.Platform.Target = BuildTarget.StandaloneWindows64;
            profile.Output.OutputRoot = tempRoot;
            BuildPipelineRunner.ClearActive();
        }

        /// <summary>
        /// 每个用例后的清理：清除活动标记并删除临时目录。
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            BuildPipelineRunner.ClearActive();
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, true);
            }
        }

        /// <summary>
        /// 测试假步骤：记录执行次数，返回预设结果，可注入执行回调。
        /// </summary>
        private sealed class RecordingStep : BuildPipelineStepBase
        {
            private readonly string id;
            private readonly int order;
            private readonly BuildStepResult result;
            private readonly Action<BuildPipelineContext> onExecute;
            private readonly BuildPipelineStage stage;

            /// <summary>步骤实际执行次数。</summary>
            public int ExecuteCount;

            /// <summary>
            /// 创建假步骤。
            /// </summary>
            /// <param name="id">步骤 Id。</param>
            /// <param name="order">排序值。</param>
            /// <param name="result">预设返回结果；为空时返回成功。</param>
            /// <param name="onExecute">执行回调，可为空。</param>
            public RecordingStep(
                string id,
                int order = 0,
                BuildStepResult result = null,
                Action<BuildPipelineContext> onExecute = null,
                BuildPipelineStage stage = BuildPipelineStage.PrepareData)
            {
                this.id = id;
                this.order = order;
                this.result = result ?? BuildStepResult.Succeeded("ok");
                this.onExecute = onExecute;
                this.stage = stage;
            }

            /// <summary>步骤所属阶段。</summary>
            public override BuildPipelineStage Stage => stage;

            /// <summary>步骤唯一 Id。</summary>
            public override string Id
            {
                get { return id; }
            }

            /// <summary>排序值。</summary>
            public override int Order
            {
                get { return order; }
            }

            /// <summary>执行步骤：记录次数并触发回调后返回预设结果。</summary>
            public override BuildStepResult Execute(BuildPipelineContext context)
            {
                ExecuteCount++;
                if (onExecute != null)
                {
                    onExecute(context);
                }
                return result;
            }
        }

        /// <summary>
        /// 运行器对注入的乱序步骤按 Order 升序、同 Order 按 Id 字典序执行。
        /// </summary>
        [Test]
        public void Runner_ExecutesStepsInOrder()
        {
            List<string> executed = new List<string>();
            RecordingStep z = new RecordingStep(
                "z", 5, BuildStepResult.Succeeded("ok"),
                context => executed.Add("z"));
            RecordingStep a = new RecordingStep(
                "a", 1, BuildStepResult.Succeeded("ok"),
                context => executed.Add("a"));
            RecordingStep m = new RecordingStep(
                "m", 1, BuildStepResult.Succeeded("ok"),
                context => executed.Add("m"));

            BuildPipelineRunner runner = BuildPipelineRunner.StartNew(
                profile,
                tempRoot,
                new List<IBuildPipelineStep> { z, a, m });
            BuildRunResult result = runner.Execute();

            Assert.That(result.Succeeded, Is.True);
            CollectionAssert.AreEqual(new[] { "a", "m", "z" }, executed);
            Assert.That(result.FinalState.CurrentStepIndex, Is.EqualTo(3));
        }

        /// <summary>
        /// 全部步骤成功后任务进入 Succeeded，且每个步骤只执行一次。
        /// </summary>
        [Test]
        public void Runner_Execute_Success_CompletesAllSteps()
        {
            profile.Platform.PublicVersion = "1.2.0";
            profile.Platform.BuildNumber = 1;
            profile.Platform.AutoIncrementBuildNumber = true;
            RecordingStep a = new RecordingStep("a", 0);
            RecordingStep b = new RecordingStep("b", 1);
            RecordingStep c = new RecordingStep("c", 2);

            BuildPipelineRunner runner = BuildPipelineRunner.StartNew(
                profile,
                tempRoot,
                new List<IBuildPipelineStep> { a, b, c });
            BuildRunResult result = runner.Execute();

            Assert.That(result.Succeeded, Is.True);
            Assert.That(result.Cancelled, Is.False);
            Assert.That(result.FinalState.Phase, Is.EqualTo(BuildPipelinePhase.Succeeded));
            Assert.That(a.ExecuteCount, Is.EqualTo(1));
            Assert.That(b.ExecuteCount, Is.EqualTo(1));
            Assert.That(c.ExecuteCount, Is.EqualTo(1));
            Assert.That(result.FinalState.CompletedSteps.Count, Is.EqualTo(3));
            Assert.That(result.FinalState.PublicVersion, Is.EqualTo("1.2.0"));
            Assert.That(result.FinalState.BuildNumber, Is.EqualTo(1),
                "任务状态必须保留本次产物使用的构建号。");
            Assert.That(profile.Platform.BuildNumber, Is.EqualTo(2),
                "成功后 Profile 应递增为下一次构建号。");
        }

        /// <summary>Assets Recipe 成功不得消耗 Player Build Number。</summary>
        [Test]
        public void Runner_AssetsSuccess_DoesNotIncrementPlayerBuildNumber()
        {
            profile.Recipe = BuildRecipe.Player;
            profile.Platform.BuildNumber = 7;
            profile.Platform.AutoIncrementBuildNumber = true;

            BuildPipelineRunner runner = BuildPipelineRunner.StartNew(
                profile,
                tempRoot,
                new List<IBuildPipelineStep> { new RecordingStep("assets") },
                BuildRecipe.Assets);
            BuildRunResult result = runner.Execute();

            Assert.That(result.Succeeded, Is.True);
            Assert.That(profile.Platform.BuildNumber, Is.EqualTo(7),
                "Assets Recipe 不应递增 Player Build Number。");
        }

        /// <summary>
        /// 仅资源类 Recipe 的执行报告应写入 Bundles/BuildReports/{创建时间}_{Recipe}，
        /// 不得使用或创建 Player 产物目录。
        /// </summary>
        [TestCase(BuildRecipe.Assets)]
        [TestCase(BuildRecipe.HotUpdate)]
        public void Runner_AssetOnlyRecipe_ReportTargetsBundlesBuildReports(
            BuildRecipe recipe)
        {
            string reportRoot = null;
            string reportDirectory = null;
            string reportTaskId = null;

            BuildPipelineRunner runner = BuildPipelineRunner.StartNew(
                profile,
                tempRoot,
                new List<IBuildPipelineStep>
                {
                    new RecordingStep(
                        "assets",
                        stage: BuildPipelineStage.BuildAssets)
                },
                recipe,
                reportWriter: (report, root, directory, taskId) =>
                {
                    reportRoot = root;
                    reportDirectory = directory;
                    reportTaskId = taskId;
                    return Path.Combine(root, directory, BuildReportWriter.ReportFileName);
                });
            Assert.That(runner.Context.Recipe, Is.EqualTo(recipe));
            BuildRunResult result = runner.Execute();

            Assert.That(result.Succeeded, Is.True);
            Assert.That(
                Path.GetFullPath(reportRoot),
                Is.EqualTo(Path.GetFullPath(Path.Combine(
                    Path.GetDirectoryName(Application.dataPath),
                    "Bundles"))));
            Assert.That(
                reportDirectory,
                Is.EqualTo(BuildReportWriter.GetAssetOnlyReportDirectory(
                    result.FinalState)));
            Assert.That(reportDirectory, Does.Contain(recipe.ToString()));
            Assert.That(reportDirectory, Does.Not.Contain(result.FinalState.TaskId));
            Assert.That(reportTaskId, Is.EqualTo(result.FinalState.TaskId));
        }

        /// <summary>
        /// 命令行覆盖构建号时，步骤读取覆盖值，但源 Profile 计数器不递增。
        /// </summary>
        [Test]
        public void Runner_BuildNumberOverride_DoesNotModifySourceProfile()
        {
            profile.Platform.BuildNumber = 7;
            profile.Platform.AutoIncrementBuildNumber = true;
            int observedBuildNumber = 0;
            BuildTaskOverrides taskOverrides = new BuildTaskOverrides
            {
                HasBuildNumber = true,
                BuildNumber = 99
            };

            BuildPipelineRunner runner = BuildPipelineRunner.StartNew(
                profile,
                tempRoot,
                new List<IBuildPipelineStep>
                {
                    new RecordingStep(
                        "core.build-player",
                        onExecute: context => observedBuildNumber =
                            context.Profile.Platform.BuildNumber,
                        stage: BuildPipelineStage.BuildPlayer)
                },
                BuildRecipe.Player,
                taskOverrides);
            BuildRunResult result = runner.Execute();

            Assert.That(result.Succeeded, Is.True);
            Assert.That(observedBuildNumber, Is.EqualTo(99));
            Assert.That(result.FinalState.BuildNumber, Is.EqualTo(99));
            Assert.That(result.FinalState.TaskOverrides.HasBuildNumber, Is.True);
            Assert.That(profile.Platform.BuildNumber, Is.EqualTo(7));
        }

        private const string PlayerPath = "ProjectSettings/ProjectSettings.asset";
        private const string ScenesPath = "ProjectSettings/EditorBuildSettings.asset";

        /// <summary>隔离模拟原生构建的写盘和测试清理；运行器收尾期间不替它过滤无关资产。</summary>
        private sealed class SettingsWriteProbe : AssetModificationProcessor
        {
            private static bool writingFixture;

            /// <summary>模拟其他插件拒绝写回项目设置。</summary>
            internal static bool RejectPlayer;

            private static string[] OnWillSaveAssets(string[] paths)
            {
                if (writingFixture)
                {
                    return Array.FindAll(paths, path => path == PlayerPath || path == ScenesPath);
                }
                return RejectPlayer ? Array.FindAll(paths, path => path != PlayerPath) : paths;
            }

            /// <summary>只写测试涉及的两份设置，不能依赖待测的事务实现清理现场。</summary>
            internal static void Save()
            {
                writingFixture = true;
                try
                {
                    AssetDatabase.SaveAssets();
                }
                finally
                {
                    writingFixture = false;
                }
            }
        }

        private static void RequireSavedWindowsSettings()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64
                || EditorUtility.IsDirty(AssetDatabase.LoadAllAssetsAtPath(PlayerPath)[0])
                || EditorUtility.IsDirty(AssetDatabase.LoadAllAssetsAtPath(ScenesPath)[0]))
            {
                Assert.Ignore("本测试要求 Windows 目标且项目设置和构建场景均已保存。");
            }
        }

        /// <summary>FK-004：原工程使用 Mono 且场景清单为空，指定与配置相同的编号构建 IL2CPP。</summary>
        [Test]
        public void Runner_ApplyProfile_RestoresEmptyScenesAndMonoBeforeReport()
        {
            RequireSavedWindowsSettings();
            var target = UnityEditor.Build.NamedBuildTarget.Standalone;
            var originalBackend = PlayerSettings.GetScriptingBackend(target);
            var originalScenes = EditorBuildSettings.scenes;
            string guid = AssetDatabase.FindAssets("t:SceneAsset").FirstOrDefault();
            Assert.That(guid, Is.Not.Null);
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(AssetDatabase.GUIDToAssetPath(guid));
            profile.Scenes.Add(new BuildSceneEntry { Scene = scene });
            var platform = profile.Platform;
            platform.ApplicationIdentifier = PlayerSettings.GetApplicationIdentifier(target);
            platform.CompanyName = PlayerSettings.companyName;
            platform.ProductName = PlayerSettings.productName;
            platform.PublicVersion = PlayerSettings.bundleVersion == "1.0.4" ? "1.0.5" : "1.0.4";
            platform.BuildNumber = 4;
            platform.AutoIncrementBuildNumber = true;
            platform.ScriptingBackend = ScriptingImplementation.IL2CPP;
            platform.ApiCompatibilityLevel = PlayerSettings.GetApiCompatibilityLevel(target);
            platform.ManagedStrippingLevel = PlayerSettings.GetManagedStrippingLevel(target);
            platform.IncrementalGC = PlayerSettings.gcIncremental;
            platform.Il2CppCodeGeneration = PlayerSettings.GetIl2CppCodeGeneration(target);
            platform.CppCompilerConfiguration = PlayerSettings.GetIl2CppCompilerConfiguration(target);
            try
            {
                PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.Mono2x);
                EditorBuildSettings.scenes = Array.Empty<EditorBuildSettingsScene>();
                SettingsWriteProbe.Save();
                byte[] playerBytes = File.ReadAllBytes(PlayerPath);
                byte[] sceneBytes = File.ReadAllBytes(ScenesPath);

                bool written = false;
                bool restoredBeforeReport = false;
                var step = new RecordingStep("core.build-player",
                    stage: BuildPipelineStage.BuildPlayer,
                    onExecute: context =>
                    {
                        SettingsWriteProbe.Save();
                        written = PlayerSettings.GetScriptingBackend(target) == ScriptingImplementation.IL2CPP
                            && EditorBuildSettings.scenes.Length == 1
                            && !playerBytes.SequenceEqual(File.ReadAllBytes(PlayerPath))
                            && !sceneBytes.SequenceEqual(File.ReadAllBytes(ScenesPath));
                    });
                var runner = BuildPipelineRunner.StartNew(
                    profile, tempRoot, new IBuildPipelineStep[] { new ApplyBuildProfileStep(), step },
                    BuildRecipe.Player, new BuildTaskOverrides { HasBuildNumber = true, BuildNumber = 4 },
                    (report, root, directory, taskId) =>
                    {
                        restoredBeforeReport = File.Exists(Path.Combine(tempRoot, "task.lock"))
                            && File.Exists(Path.Combine(tempRoot, "settings-snapshot.json"))
                            && playerBytes.SequenceEqual(File.ReadAllBytes(PlayerPath))
                            && sceneBytes.SequenceEqual(File.ReadAllBytes(ScenesPath));
                        return Path.Combine(tempRoot, "build-report.json");
                    });

                BuildRunResult result = runner.Execute();
                Assert.That(result.Succeeded, Is.True, result.ReportText);
                Assert.That(written, Is.True);
                Assert.That(restoredBeforeReport, Is.True);
                Assert.That(EditorBuildSettings.scenes, Is.Empty);
                Assert.That(PlayerSettings.GetScriptingBackend(target), Is.EqualTo(ScriptingImplementation.Mono2x));
                Assert.That(platform.BuildNumber, Is.EqualTo(4));
                Assert.That(File.Exists(Path.Combine(tempRoot, "task.lock")), Is.False);
            }
            finally
            {
                PlayerSettings.SetScriptingBackend(target, originalBackend);
                EditorBuildSettings.scenes = originalScenes;
                SettingsWriteProbe.Save();
            }
        }

        /// <summary>
        /// 模拟原生构建将临时配置写入磁盘。任务结束时两份工程设置必须已恢复，
        /// 只有成功且允许自动递增的任务可写源 Profile，不得保存其他脏资产。
        /// </summary>
        /// <param name="overrideNumber">是否指定本次构建号。</param>
        /// <param name="increment">是否开启自动递增。</param>
        /// <param name="phase">模拟的任务终态。</param>
        [Test]
        public void Runner_RestoresSettingsOnDisk(
            [Values] bool overrideNumber,
            [Values] bool increment,
            [Values(BuildPipelinePhase.Succeeded, BuildPipelinePhase.Failed,
                BuildPipelinePhase.Cancelled)] BuildPipelinePhase phase)
        {
            RequireSavedWindowsSettings();
            var target = UnityEditor.Build.NamedBuildTarget.Standalone;
            string version = PlayerSettings.bundleVersion;
            var backend = PlayerSettings.GetScriptingBackend(target);
            var originalScenes = EditorBuildSettings.scenes;
            var temporaryScenes = Array.Empty<EditorBuildSettingsScene>();
            if (originalScenes.Length == 0)
            {
                string scene = AssetDatabase.FindAssets("t:SceneAsset").FirstOrDefault();
                Assert.That(scene, Is.Not.Null, "需要一个场景资产以模拟临时构建清单。");
                temporaryScenes = new[] { new EditorBuildSettingsScene(AssetDatabase.GUIDToAssetPath(scene), true) };
            }

            byte[] playerBytes = File.ReadAllBytes(PlayerPath);
            byte[] sceneBytes = File.ReadAllBytes(ScenesPath);
            string prefix = "Assets/URFBuildTest_" + Guid.NewGuid().ToString("N");
            string profilePath = prefix + ".asset";
            string otherPath = prefix + "_Other.asset";
            try
            {
                profile.Platform.BuildNumber = 4;
                profile.Platform.AutoIncrementBuildNumber = increment;
                profile.Platform.PublicVersion = version == "1.0.4" ? "1.0.5" : "1.0.4";
                profile.Platform.ScriptingBackend = backend == ScriptingImplementation.IL2CPP
                    ? ScriptingImplementation.Mono2x : ScriptingImplementation.IL2CPP;
                AssetDatabase.CreateAsset(profile, profilePath);
                var other = ScriptableObject.CreateInstance<UnityRFrameworkBuildProfile>();
                AssetDatabase.CreateAsset(other, otherPath);
                byte[] profileBytes = File.ReadAllBytes(profilePath);
                byte[] otherBytes = File.ReadAllBytes(otherPath);
                other.Platform.ProductName = "UnsavedEdit";
                EditorUtility.SetDirty(other);

                bool playerWritten = false;
                bool scenesWritten = false;
                var step = new RecordingStep(
                    "core.build-player",
                    stage: BuildPipelineStage.BuildPlayer,
                    result: phase == BuildPipelinePhase.Failed ? BuildStepResult.Failed("模拟失败", null)
                        : phase == BuildPipelinePhase.Cancelled ? BuildStepResult.Cancelled("模拟取消")
                        : BuildStepResult.Succeeded("模拟构建"),
                    onExecute: context =>
                    {
                        context.SettingsTransaction.MarkApplied();
                        PlayerSettings.bundleVersion = context.Profile.Platform.PublicVersion;
                        PlayerSettings.SetScriptingBackend(target, context.Profile.Platform.ScriptingBackend);
                        EditorBuildSettings.scenes = temporaryScenes;
                        SettingsWriteProbe.Save();
                        playerWritten = !playerBytes.SequenceEqual(File.ReadAllBytes(PlayerPath));
                        scenesWritten = !sceneBytes.SequenceEqual(File.ReadAllBytes(ScenesPath));
                    });
                var runner = BuildPipelineRunner.StartNew(
                    profile, tempRoot, new[] { step }, BuildRecipe.Player,
                    new BuildTaskOverrides { HasBuildNumber = overrideNumber, BuildNumber = 4 });
                if (phase == BuildPipelinePhase.Failed)
                {
                    LogAssert.Expect(LogType.Error, new Regex("构建结果详情"));
                }

                BuildRunResult result = runner.Execute();

                Assert.That(playerWritten && scenesWritten, Is.True,
                    $"未模拟临时写盘：Player={playerWritten}，场景={scenesWritten}。");
                Assert.That(result.FinalState.Phase, Is.EqualTo(phase), result.ReportText);
                Assert.That(result.FinalState.BuildNumber, Is.EqualTo(4));
                Assert.That(result.FinalState.RollbackState, Is.EqualTo(BuildRollbackState.Succeeded));
                Assert.That(PlayerSettings.bundleVersion, Is.EqualTo(version));
                Assert.That(PlayerSettings.GetScriptingBackend(target), Is.EqualTo(backend));
                CollectionAssert.AreEqual(
                    Array.ConvertAll(originalScenes, s => (s.path, s.enabled)),
                    Array.ConvertAll(EditorBuildSettings.scenes, s => (s.path, s.enabled)));
                CollectionAssert.AreEqual(playerBytes, File.ReadAllBytes(PlayerPath), PlayerPath);
                CollectionAssert.AreEqual(sceneBytes, File.ReadAllBytes(ScenesPath), ScenesPath);
                bool success = phase == BuildPipelinePhase.Succeeded;
                bool advanced = success && increment && !overrideNumber;
                Assert.That(profile.Platform.BuildNumber, Is.EqualTo(advanced ? 5 : 4));
                Assert.That(EditorUtility.IsDirty(profile), Is.False);
                Assert.That(profileBytes.SequenceEqual(File.ReadAllBytes(profilePath)),
                    Is.EqualTo(!advanced));
                Assert.That(EditorUtility.IsDirty(other), Is.True);
                Assert.That(other.Platform.ProductName, Is.EqualTo("UnsavedEdit"));
                CollectionAssert.AreEqual(otherBytes, File.ReadAllBytes(otherPath));
                Assert.That(File.Exists(Path.Combine(tempRoot, "task.json")), Is.EqualTo(!success));
                Assert.That(File.Exists(Path.Combine(tempRoot, "task.lock")), Is.EqualTo(!success));
                Assert.That(File.Exists(Path.Combine(tempRoot, "settings-snapshot.json")), Is.EqualTo(!success));
            }
            finally
            {
                if (PlayerSettings.bundleVersion != version)
                {
                    PlayerSettings.bundleVersion = version;
                }
                if (PlayerSettings.GetScriptingBackend(target) != backend)
                {
                    PlayerSettings.SetScriptingBackend(target, backend);
                }
                EditorBuildSettings.scenes = originalScenes;
                SettingsWriteProbe.Save();
                AssetDatabase.DeleteAsset(otherPath);
                AssetDatabase.DeleteAsset(profilePath);
            }
        }

        /// <summary>保存回调拒绝恢复时不能报告成功、递增编号或丢弃恢复凭据。</summary>
        [Test]
        public void Runner_RestoreSaveRejected_KeepsSnapshotAndLock()
        {
            var player = AssetDatabase.LoadAllAssetsAtPath(PlayerPath)[0];
            if (EditorUtility.IsDirty(player))
            {
                Assert.Ignore("本测试要求项目设置已保存。");
            }

            string version = PlayerSettings.bundleVersion;
            byte[] before = File.ReadAllBytes(PlayerPath);
            profile.Platform.AutoIncrementBuildNumber = true;
            profile.Platform.BuildNumber = 4;
            try
            {
                var step = new RecordingStep("core.build-player",
                    stage: BuildPipelineStage.BuildPlayer,
                    onExecute: context =>
                    {
                        context.SettingsTransaction.MarkApplied();
                        PlayerSettings.bundleVersion = version == "1.0.4" ? "1.0.5" : "1.0.4";
                        SettingsWriteProbe.Save();
                        SettingsWriteProbe.RejectPlayer = true;
                    });
                var runner = BuildPipelineRunner.StartNew(profile, tempRoot, new[] { step }, BuildRecipe.Player);
                LogAssert.Expect(LogType.Error, new Regex("设置恢复失败"));
                BuildRunResult result = runner.Execute();

                Assert.That(result.Succeeded, Is.False);
                Assert.That(result.FinalState.Phase, Is.EqualTo(BuildPipelinePhase.ManualIntervention));
                Assert.That(result.FinalState.RollbackState, Is.EqualTo(BuildRollbackState.Failed));
                Assert.That(result.FinalState.ErrorMessage, Does.Contain(PlayerPath));
                Assert.That(profile.Platform.BuildNumber, Is.EqualTo(4));
                Assert.That(File.Exists(Path.Combine(tempRoot, "task.lock")), Is.True);
                Assert.That(File.Exists(Path.Combine(tempRoot, "settings-snapshot.json")), Is.True);
                Assert.That(PlayerSettings.bundleVersion, Is.EqualTo(version));
                CollectionAssert.AreNotEqual(before, File.ReadAllBytes(PlayerPath));

                // 重建事务后内存已经等于快照，也必须补写上次被拒绝的文件。
                SettingsWriteProbe.RejectPlayer = false;
                BuildSettingsTransaction.Capture(
                    new BuildPipelinePersistence(tempRoot), result.FinalState.TaskId).Restore();
                CollectionAssert.AreEqual(before, File.ReadAllBytes(PlayerPath));
            }
            finally
            {
                SettingsWriteProbe.RejectPlayer = false;
                PlayerSettings.bundleVersion = version;
                SettingsWriteProbe.Save();
            }
            CollectionAssert.AreEqual(before, File.ReadAllBytes(PlayerPath));
        }

        /// <summary>
        /// Player/Release 的 Finalize 必须看到本任务成功执行过 BuildPlayer，
        /// 不能把输出目录中的旧文件当成本次构建证据。
        /// </summary>
        [Test]
        public void Runner_FinalizeWithoutCurrentPlayerEvidence_Fails()
        {
            BuildPipelineRunner runner = BuildPipelineRunner.StartNew(
                profile,
                tempRoot,
                new List<IBuildPipelineStep>
                {
                    new RecordingStep(
                        "core.finalize",
                        stage: BuildPipelineStage.Finalize)
                },
                BuildRecipe.Player);

            UnityEngine.TestTools.LogAssert.Expect(
                LogType.Error,
                new System.Text.RegularExpressions.Regex("构建结果详情"));
            BuildRunResult result = runner.Execute();

            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.FinalState.PlayerProduced, Is.False);
            Assert.That(
                result.FinalState.ErrorMessage,
                Does.Contain("本次任务未产生 Player"));
        }

        /// <summary>Release 报告写入失败必须阻断成功并保留失败状态。</summary>
        [Test]
        public void Runner_ReleaseReportWriteFailure_BlocksSuccess()
        {
            BuildPipelineRunner runner = BuildPipelineRunner.StartNew(
                profile,
                tempRoot,
                new List<IBuildPipelineStep>
                {
                    new RecordingStep(
                        "core.build-player",
                        stage: BuildPipelineStage.BuildPlayer),
                    new RecordingStep(
                        "core.finalize",
                        stage: BuildPipelineStage.Finalize)
                },
                BuildRecipe.Release,
                reportWriter: (report, root, directory, taskId) =>
                    throw new IOException("report denied"));

            UnityEngine.TestTools.LogAssert.Expect(
                LogType.Warning,
                new System.Text.RegularExpressions.Regex("构建报告写入失败"));
            UnityEngine.TestTools.LogAssert.Expect(
                LogType.Error,
                new System.Text.RegularExpressions.Regex("构建结果详情"));
            BuildRunResult result = runner.Execute();

            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.FinalState.Phase, Is.EqualTo(BuildPipelinePhase.Failed));
            Assert.That(result.FinalState.ErrorMessage, Does.Contain("Release 构建报告"));
        }

        /// <summary>Player 报告写入失败记录警告，但不否定已完成的 Player。</summary>
        [Test]
        public void Runner_PlayerReportWriteFailure_IsWarningOnly()
        {
            BuildPipelineRunner runner = BuildPipelineRunner.StartNew(
                profile,
                tempRoot,
                new List<IBuildPipelineStep>
                {
                    new RecordingStep(
                        "core.build-player",
                        stage: BuildPipelineStage.BuildPlayer),
                    new RecordingStep(
                        "core.finalize",
                        stage: BuildPipelineStage.Finalize)
                },
                BuildRecipe.Player,
                reportWriter: (report, root, directory, taskId) =>
                    throw new IOException("report denied"));

            UnityEngine.TestTools.LogAssert.Expect(
                LogType.Warning,
                new System.Text.RegularExpressions.Regex("构建报告写入失败"));
            BuildRunResult result = runner.Execute();

            Assert.That(result.Succeeded, Is.True);
            Assert.That(result.FinalState.Phase, Is.EqualTo(BuildPipelinePhase.Succeeded));
        }

        /// <summary>获取任务锁失败时不得写入设置快照。</summary>
        [Test]
        public void Runner_StartNew_WhenLocked_DoesNotWriteSnapshot()
        {
            BuildPipelinePersistence persistence =
                new BuildPipelinePersistence(tempRoot);
            BuildPipelineState holder = new BuildPipelineState
            {
                TaskId = "holder",
                ProfileName = "Holder"
            };
            Assert.That(persistence.TryAcquireLock(holder, out string error),
                Is.True, error);

            try
            {
                Assert.Throws<InvalidOperationException>(() =>
                    BuildPipelineRunner.StartNew(
                        profile,
                        tempRoot,
                        new List<IBuildPipelineStep>
                        {
                            new RecordingStep("assets")
                        },
                        BuildRecipe.Assets));

                Assert.That(
                    File.Exists(Path.Combine(
                        tempRoot,
                        BuildPipelinePersistence.SnapshotFileName)),
                    Is.False,
                    "未取得锁的任务不得写快照。");
            }
            finally
            {
                persistence.ReleaseLock();
            }
        }

        /// <summary>
        /// 每个步骤执行时检查点已落盘：中途读取状态文件可看到当前索引与已完成记录。
        /// </summary>
        [Test]
        public void Runner_Execute_Success_PersistsCheckpoints()
        {
            BuildPipelinePersistence persistence =
                new BuildPipelinePersistence(tempRoot);
            bool checkpointSeen = false;
            RecordingStep b = new RecordingStep(
                "b",
                1,
                BuildStepResult.Succeeded("ok"),
                context =>
                {
                    BuildPipelineState midState = persistence.LoadState();
                    checkpointSeen = midState != null
                        && midState.CurrentStepIndex == 1
                        && midState.CompletedSteps.Count == 1
                        && midState.CompletedSteps[0].StepId == "a";
                });

            BuildPipelineRunner runner = BuildPipelineRunner.StartNew(
                profile,
                tempRoot,
                new List<IBuildPipelineStep>
                {
                    new RecordingStep("a", 0),
                    b,
                    new RecordingStep("c", 2)
                });
            BuildRunResult result = runner.Execute();

            Assert.That(result.Succeeded, Is.True);
            Assert.That(checkpointSeen, Is.True);
        }

        /// <summary>
        /// 执行中请求取消后，未开始的后续步骤不再执行，任务进入 Cancelled；
        /// 失败与取消任务按契约保留状态与锁等待决策，会话标记同时清除。
        /// </summary>
        [Test]
        public void Runner_Cancel_PreventsFutureSteps()
        {
            BuildPipelineRunner runner = null;
            RecordingStep b = new RecordingStep(
                "b",
                1,
                BuildStepResult.Succeeded("ok"),
                context => runner.Cancel());
            RecordingStep c = new RecordingStep("c", 2);

            runner = BuildPipelineRunner.StartNew(
                profile,
                tempRoot,
                new List<IBuildPipelineStep>
                {
                    new RecordingStep("a", 0),
                    b,
                    c
                });
            BuildRunResult result = runner.Execute();

            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.Cancelled, Is.True);
            Assert.That(result.FinalState.Phase, Is.EqualTo(BuildPipelinePhase.Cancelled));
            Assert.That(c.ExecuteCount, Is.EqualTo(0));

            // 取消任务保留状态与锁，等待继续或作废；会话标记不再指向该任务。
            BuildPipelinePersistence persistence =
                new BuildPipelinePersistence(tempRoot);
            Assert.That(File.Exists(Path.Combine(tempRoot, "task.json")), Is.True);
            Assert.That(File.Exists(Path.Combine(tempRoot, "task.lock")), Is.True);
            Assert.That(BuildPipelineRecovery.GetActiveTaskId(), Is.Empty);

            persistence.ReleaseLock();
            persistence.DeleteState();
        }

        /// <summary>
        /// 已有任务持锁时，再次启动新任务直接失败，不产生第二个任务。
        /// </summary>
        [Test]
        public void Runner_StartNew_WhenLocked_Throws()
        {
            BuildPipelineRunner first = BuildPipelineRunner.StartNew(
                profile,
                tempRoot,
                new List<IBuildPipelineStep> { new RecordingStep("a") });

            Assert.Throws<InvalidOperationException>(() =>
                BuildPipelineRunner.StartNew(
                    profile,
                    tempRoot,
                    new List<IBuildPipelineStep> { new RecordingStep("b") }));

            first.Execute();
        }

        /// <summary>
        /// 任务执行完毕后锁文件与状态文件被清理，活动标记复位，可再次启动新任务。
        /// </summary>
        [Test]
        public void Runner_Finish_ReleasesLockAndCleansState()
        {
            BuildPipelineRunner runner = BuildPipelineRunner.StartNew(
                profile,
                tempRoot,
                new List<IBuildPipelineStep> { new RecordingStep("a") });
            string lockPath = Path.Combine(tempRoot, "task.lock");
            string statePath = Path.Combine(tempRoot, "task.json");

            Assert.That(File.Exists(lockPath), Is.True);
            Assert.That(File.Exists(statePath), Is.True);

            BuildRunResult result = runner.Execute();

            Assert.That(result.Succeeded, Is.True);
            Assert.That(File.Exists(lockPath), Is.False);
            Assert.That(File.Exists(statePath), Is.False);
            Assert.That(BuildPipelineRunner.HasActiveTask, Is.False);

            BuildPipelineRunner again = BuildPipelineRunner.StartNew(
                profile,
                tempRoot,
                new List<IBuildPipelineStep> { new RecordingStep("b") });
            Assert.That(again.Execute().Succeeded, Is.True);
        }

        /// <summary>
        /// 恢复任务时跳过已完成步骤，只执行剩余步骤。
        /// </summary>
        [Test]
        public void Runner_Resume_SkipsCompletedSteps()
        {
            BuildPipelineState state = new BuildPipelineState
            {
                TaskId = "test-task",
                ProfileName = profile.name,
                Phase = BuildPipelinePhase.Running,
                StepIds = new List<string> { "a", "b", "c" },
                CurrentStepIndex = 2
            };
            state.CompletedSteps.Add(
                new BuildStepRecord
                {
                    StepId = "a",
                    Status = BuildStepStatus.Succeeded.ToString()
                });
            state.CompletedSteps.Add(
                new BuildStepRecord
                {
                    StepId = "b",
                    Status = BuildStepStatus.Succeeded.ToString()
                });
            BuildPipelinePersistence persistence =
                new BuildPipelinePersistence(tempRoot);
            persistence.SaveState(state);

            RecordingStep a = new RecordingStep("a", 0);
            RecordingStep b = new RecordingStep("b", 1);
            RecordingStep c = new RecordingStep("c", 2);
            BuildPipelineRunner runner = BuildPipelineRunner.Resume(
                state,
                tempRoot,
                new List<IBuildPipelineStep> { a, b, c },
                profile);
            BuildRunResult result = runner.Execute();

            Assert.That(result.Succeeded, Is.True);
            Assert.That(a.ExecuteCount, Is.EqualTo(0));
            Assert.That(b.ExecuteCount, Is.EqualTo(0));
            Assert.That(c.ExecuteCount, Is.EqualTo(1));
            Assert.That(result.FinalState.CurrentStepIndex, Is.EqualTo(3));
            Assert.That(result.FinalState.CompletedSteps.Count, Is.EqualTo(3));
        }

        /// <summary>
        /// 状态文件不存在时 LoadState 返回空。
        /// </summary>
        [Test]
        public void Persistence_LoadState_WhenMissing_ReturnsNull()
        {
            BuildPipelinePersistence persistence =
                new BuildPipelinePersistence(tempRoot);
            Assert.That(persistence.LoadState(), Is.Null);
        }

        /// <summary>
        /// 状态保存与加载往返一致，字段完整保留。
        /// </summary>
        [Test]
        public void Persistence_StateRoundTrip_PreservesData()
        {
            BuildPipelineState state = new BuildPipelineState
            {
                TaskId = "roundtrip",
                ProfileName = "P",
                TargetName = "StandaloneWindows64",
                FlavorName = "Release",
                Phase = BuildPipelinePhase.Running,
                StepIds = new List<string> { "a", "b" },
                CurrentStepIndex = 1,
                CreatedAt = DateTime.Now.ToString("o"),
                UpdatedAt = DateTime.Now.ToString("o")
            };
            state.CompletedSteps.Add(
                new BuildStepRecord
                {
                    StepId = "a",
                    Status = BuildStepStatus.Succeeded.ToString(),
                    Message = "ok",
                    StartedAt = "2026-08-19T00:00:00",
                    FinishedAt = "2026-08-19T00:00:01"
                });

            BuildPipelinePersistence persistence =
                new BuildPipelinePersistence(tempRoot);
            persistence.SaveState(state);

            BuildPipelineState loaded = persistence.LoadState();
            Assert.That(loaded, Is.Not.Null);
            Assert.That(loaded.TaskId, Is.EqualTo("roundtrip"));
            Assert.That(loaded.ProfileName, Is.EqualTo("P"));
            Assert.That(loaded.TargetName, Is.EqualTo("StandaloneWindows64"));
            Assert.That(loaded.FlavorName, Is.EqualTo("Release"));
            Assert.That(loaded.Phase, Is.EqualTo(BuildPipelinePhase.Running));
            Assert.That(loaded.CurrentStepIndex, Is.EqualTo(1));
            Assert.That(loaded.StepIds.Count, Is.EqualTo(2));
            Assert.That(loaded.CompletedSteps.Count, Is.EqualTo(1));
            Assert.That(loaded.CompletedSteps[0].StepId, Is.EqualTo("a"));
            Assert.That(loaded.CompletedSteps[0].Message, Is.EqualTo("ok"));
        }

        /// <summary>
        /// 注册表缓存失效后重新扫描不抛异常，返回列表非空。
        /// </summary>
        [Test]
        public void Registry_InvalidateAndGetAll_NoThrow()
        {
            BuildPipelineStepRegistry.InvalidateCache();
            IReadOnlyList<IBuildPipelineStep> steps =
                BuildPipelineStepRegistry.GetAll();
            Assert.That(steps, Is.Not.Null);
        }
    }
}
