using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HybridCLR;
using HybridCLR.Commands;
using HybridCLR.Installer;
using HybridCLR.Settings;
using RFramework;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityRFramework.Expansion;

namespace UnityRFramework.Editor
{
    /// <summary>
    /// 配置 HybridCLR，并将当前平台产物整理为可由 ResourceModule 加载的资源。
    /// </summary>
    public static class HybridCLRArtifactBuilder
    {
        /// <summary>
        /// 校验当前 HybridCLR 设置和目标平台。
        /// </summary>
        [MenuItem("UnityRFramework/Expansion/HybridCLR/配置并校验")]
        public static void ConfigureAndValidate()
        {
            HybridCLRSettings settings = HybridCLRSettings.instance;
            settings.enable = true;
            HybridCLRSettings.Save();
            if ((settings.hotUpdateAssemblyDefinitions == null
                    || settings.hotUpdateAssemblyDefinitions.Length == 0)
                && (settings.hotUpdateAssemblies == null
                    || settings.hotUpdateAssemblies.Length == 0))
            {
                throw new RFrameworkException(
                    "HybridCLR has no configured hot update assembly.");
            }

            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            BuildTargetGroup group = BuildPipeline.GetBuildTargetGroup(target);
            if (PlayerSettings.GetScriptingBackend(group)
                != ScriptingImplementation.IL2CPP)
            {
                PlayerSettings.SetScriptingBackend(
                    group,
                    ScriptingImplementation.IL2CPP);
            }

            Debug.Log(
                $"[HybridCLR] Settings validated for '{target}'. "
                + $"Hot update assemblies: "
                + $"{string.Join(", ", SettingsUtil.HotUpdateAssemblyNamesExcludePreserved)}.");
        }

        /// <summary>
        /// 将调用方提供的热更新 asmdef 并入 HybridCLR 设置。
        /// </summary>
        /// <param name="hotUpdateAsmdefPath">热更新 asmdef 的 Assets 路径。</param>
        public static void ConfigureProject(string hotUpdateAsmdefPath)
        {
            AssemblyDefinitionAsset hotUpdateAsmdef =
                AssetDatabase.LoadAssetAtPath<AssemblyDefinitionAsset>(
                    hotUpdateAsmdefPath);
            if (hotUpdateAsmdef == null)
            {
                throw new RFrameworkException(
                    $"HybridCLR hot update asmdef is missing: "
                    + $"'{hotUpdateAsmdefPath}'.");
            }

            HybridCLRSettings settings = HybridCLRSettings.instance;
            settings.enable = true;
            settings.hotUpdateAssemblyDefinitions = AppendDistinct(
                settings.hotUpdateAssemblyDefinitions,
                hotUpdateAsmdef);
            HybridCLRSettings.Save();
            ConfigureAndValidate();
        }

        /// <summary>
        /// 执行 HybridCLR 当前平台完整生成流程。
        /// </summary>
        [MenuItem("UnityRFramework/Expansion/HybridCLR/生成当前平台代码产物")]
        public static void GenerateCurrentTarget()
        {
            ConfigureAndValidate();
            string error = GetInstallationError();
            if (error != null) throw new RFrameworkException(error);
            PrebuildCommand.GenerateAll();
            Debug.Log(
                $"[HybridCLR] Generated code artifacts for "
                + $"'{EditorUserBuildSettings.activeBuildTarget}'.");
        }

        /// <summary>
        /// 编译当前平台热更新程序集，并将它与现有 Player 的 AOT 裁剪产物复制到资源目录。
        /// </summary>
        /// <param name="assetOutputRoot">以 Assets/ 开头的产物根目录。</param>
        /// <param name="entryTypeName">热更新入口类型全名。</param>
        /// <param name="codeVersion">业务代码版本。</param>
        /// <param name="hotUpdateAssemblyNames">按依赖顺序排列的热更新程序集名称。</param>
        /// <param name="patchAotAssemblies">需要发布的 AOT 补充元数据程序集。</param>
        /// <param name="includePdb">是否同时发布并加载 Portable PDB 调试符号。</param>
        /// <returns>当前 BuildTarget 名称。</returns>
        public static string CompileAndStage(
            string assetOutputRoot,
            string entryTypeName,
            string codeVersion,
            string[] hotUpdateAssemblyNames,
            string[] patchAotAssemblies,
            bool includePdb = false)
        {
            ValidateAssetOutputRoot(assetOutputRoot);
            if (string.IsNullOrWhiteSpace(entryTypeName)
                || string.IsNullOrWhiteSpace(codeVersion))
            {
                throw new RFrameworkException(
                    "HybridCLR entry type or code version is empty.");
            }

            ValidateAssemblyNames(hotUpdateAssemblyNames, "热更新");
            ValidateAssemblyNames(patchAotAssemblies, "AOT");

            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            HybridCLRPlayerBaseline.Validate(target, patchAotAssemblies);
            CompileDllCommand.CompileDll(target);
            string targetName = target.ToString();
            string targetAssetRoot =
                NormalizeAssetPath($"{assetOutputRoot}/{targetName}");
            string targetDiskRoot = AssetPathToDiskPath(targetAssetRoot);
            if (Directory.Exists(targetDiskRoot))
            {
                Directory.Delete(targetDiskRoot, true);
            }

            Directory.CreateDirectory(targetDiskRoot);

            HybridCLRHotUpdateAssemblyInfo[] hotUpdateInfos =
                StageHotUpdateAssemblies(
                target,
                targetDiskRoot,
                hotUpdateAssemblyNames,
                includePdb);
            HybridCLRAotMetadataInfo[] aotMetadata = StageAotMetadata(
                target,
                targetDiskRoot,
                patchAotAssemblies);

            HybridCLRHotUpdateManifest manifest = new HybridCLRHotUpdateManifest
            {
                codeVersion = codeVersion,
                buildTarget = targetName,
                entryTypeName = entryTypeName,
                aotMetadata = aotMetadata,
                hotUpdateAssemblies = hotUpdateInfos
            };
            manifest.Validate(targetName);
            File.WriteAllText(
                Path.Combine(targetDiskRoot, "Manifest.bytes"),
                JsonUtility.ToJson(manifest, true));

            AssetDatabase.Refresh();
            Debug.Log(
                $"[HybridCLR] Staged '{codeVersion}' artifacts at "
                + $"'{targetAssetRoot}'.");
            return targetName;
        }

        private static HybridCLRHotUpdateAssemblyInfo[] StageHotUpdateAssemblies(
            BuildTarget target,
            string targetDiskRoot,
            string[] assemblyNames,
            bool includePdb)
        {
            string sourceRoot = SettingsUtil.GetHotUpdateDllsOutputDirByTarget(target);
            string assembliesDiskRoot = Path.Combine(targetDiskRoot, "Assemblies");
            Directory.CreateDirectory(assembliesDiskRoot);
            List<HybridCLRHotUpdateAssemblyInfo> result =
                new List<HybridCLRHotUpdateAssemblyInfo>();
            foreach (string assemblyName in assemblyNames)
            {
                string sourceDll = Path.Combine(sourceRoot, assemblyName + ".dll");
                if (!File.Exists(sourceDll))
                {
                    throw new RFrameworkException(
                        $"HybridCLR hot update DLL is missing: '{sourceDll}'.");
                }

                File.Copy(
                    sourceDll,
                    Path.Combine(
                        assembliesDiskRoot,
                        assemblyName + ".dll.bytes"),
                    true);

                string pdbLocation = string.Empty;
                string sourcePdb = Path.Combine(sourceRoot, assemblyName + ".pdb");
                if (includePdb && File.Exists(sourcePdb))
                {
                    File.Copy(
                        sourcePdb,
                        Path.Combine(
                            assembliesDiskRoot,
                            assemblyName + ".pdb.bytes"),
                        true);
                    pdbLocation =
                        $"HotUpdate/{target}/Assemblies/{assemblyName}.pdb";
                }

                result.Add(new HybridCLRHotUpdateAssemblyInfo
                {
                    assemblyName = assemblyName,
                    dllLocation =
                        $"HotUpdate/{target}/Assemblies/{assemblyName}.dll",
                    pdbLocation = pdbLocation
                });
            }

            return result.ToArray();
        }

        private static HybridCLRAotMetadataInfo[] StageAotMetadata(
            BuildTarget target,
            string targetDiskRoot,
            string[] assemblyNames)
        {
            string sourceRoot = SettingsUtil.GetAssembliesPostIl2CppStripDir(target);
            string aotDiskRoot = Path.Combine(targetDiskRoot, "AOT");
            Directory.CreateDirectory(aotDiskRoot);

            List<HybridCLRAotMetadataInfo> result =
                new List<HybridCLRAotMetadataInfo>();
            foreach (string assemblyName in assemblyNames)
            {
                string sourceDll = Path.Combine(sourceRoot, assemblyName + ".dll");
                if (!File.Exists(sourceDll))
                {
                    throw new RFrameworkException(
                        $"HybridCLR stripped AOT DLL is missing: '{sourceDll}'.");
                }

                File.Copy(
                    sourceDll,
                    Path.Combine(aotDiskRoot, assemblyName + ".dll.bytes"),
                    true);
                result.Add(new HybridCLRAotMetadataInfo
                {
                    assemblyName = assemblyName,
                    location = $"HotUpdate/{target}/AOT/{assemblyName}.dll"
                });
            }

            return result.ToArray();
        }

        private static AssemblyDefinitionAsset[] AppendDistinct(
            AssemblyDefinitionAsset[] source,
            AssemblyDefinitionAsset value)
        {
            List<AssemblyDefinitionAsset> result = source?
                .Where(item => item != null)
                .ToList() ?? new List<AssemblyDefinitionAsset>();
            if (!result.Contains(value))
            {
                result.Add(value);
            }

            return result.ToArray();
        }

        internal static string GetInstallationError()
        {
            var installer = new InstallerController();
            if (installer.HasInstalledHybridCLR()
                && installer.InstalledLibil2cppVersion == installer.PackageVersion)
            {
                return null;
            }

            return $"请通过 HybridCLR/Installer... 安装与插件 {installer.PackageVersion} 匹配的原生环境。"
                + "旧版 HybridCLRData 不能复用。";
        }

        internal static void ValidateAssemblyNames(string[] names, string kind)
        {
            if (names == null || names.Length == 0)
                throw new RFrameworkException($"HybridCLR {kind} 程序集清单为空。");

            var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string name in names)
            {
                if (string.IsNullOrWhiteSpace(name) || name.Trim() != name
                    || name.IndexOfAny(new[] { '/', '\\', ':' }) >= 0
                    || name == "." || name == ".."
                    || name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
                    || !unique.Add(name))
                    throw new RFrameworkException($"HybridCLR {kind} 程序集名称无效或重复：'{name}'。请填写不含路径和 .dll 的名称。");
            }
        }

        internal static void ValidateAssetOutputRoot(string assetOutputRoot)
        {
            string normalized = NormalizeAssetPath(assetOutputRoot);
            // 暂存会重建当前平台目录，禁止根目录、相对跳转和 Windows 会截断的路径段。
            if (string.IsNullOrEmpty(normalized)
                || !normalized.StartsWith("Assets/", StringComparison.Ordinal)
                || normalized.Split('/').Any(segment => string.IsNullOrWhiteSpace(segment)
                    || segment.Trim() != segment || segment.EndsWith(".", StringComparison.Ordinal)
                    || segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || segment.Contains(":")))
            {
                throw new RFrameworkException(
                    $"HybridCLR 输出目录必须是 Assets/ 下的有效子目录：'{assetOutputRoot}'。");
            }
        }

        private static string AssetPathToDiskPath(string assetPath)
        {
            return Path.Combine(
                Directory.GetParent(Application.dataPath).FullName,
                assetPath.Replace('/', Path.DirectorySeparatorChar));
        }

        private static string NormalizeAssetPath(string path)
        {
            return path?.Replace('\\', '/').TrimEnd('/');
        }
    }
}
