"""验证导入清单与打包目录一致，独立脚本仍可随工具集发布。"""

from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from build_upm_packages import ROOT, build_core_package, build_samples_package, load_manifests


class SamplesPackageTests(unittest.TestCase):
    def setUp(self):
        self.core_manifest, self.manifest = load_manifests()
        self.files = [p.relative_to(ROOT) for p in (ROOT / "Samples").rglob("*") if p.is_file()]

    def test_maintenance_files_are_not_distributed(self):
        docs = [p.relative_to(ROOT) for p in (ROOT / "Docs~").rglob("*") if p.is_file()]
        self.assertTrue(docs, "未找到仓库维护文档，无法验证打包排除规则。")
        with TemporaryDirectory() as directory:
            core = Path(directory) / "core"
            samples = Path(directory) / "samples"
            core.mkdir()
            samples.mkdir()
            internal = [Path("AGENTS.md"), Path("AGENTS.md.meta"), Path("Docs~.meta")]
            files = self.files + internal + docs + [Path("README.md"), Path("README.md.meta")]
            build_core_package(core, files, self.core_manifest)
            build_samples_package(samples, files, self.manifest)
            for package in (core, samples):
                self.assertFalse((package / "Docs~").exists())
                for name in internal:
                    self.assertFalse((package / name).exists())
                self.assertTrue((package / "README.md").is_file())
                self.assertTrue((package / "README.md.meta").is_file())

    def test_missing_catalog_entry_blocks_publication(self):
        with TemporaryDirectory() as directory:
            self.files.append(Path("Samples/Sample.Unlisted/Component.cs"))
            with self.assertRaisesRegex(ValueError, "Sample.Unlisted"):
                build_samples_package(Path(directory), self.files, self.manifest)

    def test_standalone_ui_controls_and_tooltip_are_packaged_separately(self):
        with TemporaryDirectory() as directory:
            output = Path(directory)
            build_samples_package(output, self.files, self.manifest)
            samples = output / "Samples~"
            groups = {
                "ColorPicker": ("Runtime/ColorPicker", "Runtime/ColorPlane", "Editor/ColorPickerMenu"),
                "SoftKeyboard": ("Runtime/SoftKeyboard", "Editor/SoftKeyboardMenu"),
                "VideoPlayer": ("Runtime/VideoPlayerPanel", "Editor/VideoPlayerMenu"),
                "Carousel": ("Runtime/PagedCarousel", "Editor/CarouselMenu"),
                "UI": ("Runtime/UI/PointerTooltip",),
            }
            for group, names in groups.items():
                root = samples / f"Expansion.{group}"
                for name in names:
                    script = root / "Scripts" / (name + ".cs")
                    self.assertTrue(script.is_file(), script)
                    self.assertTrue(script.with_suffix(".cs.meta").is_file(), script)
                    self.assertEqual([script], list(samples.rglob(script.name)))
                self.assertTrue((root / "README.md").is_file())
                self.assertFalse((root / "Tests").exists())
                self.assertFalse((root / "Tests.meta").exists())
                self.assertFalse(list(root.rglob("*.asmdef")))

    def test_importable_utilities_and_security_without_editor_tests(self):
        with TemporaryDirectory() as directory:
            output = Path(directory)
            build_samples_package(output, self.files, self.manifest)
            samples = output / "Samples~"
            utilities = samples / "Sample.Utilities"
            groups = {
                "Runtime/Scene": ("OrbitCameraController", "Billboard"),
                "Runtime/UI": ("UGUIDrag", "RectTransformExtensions", "TabFocusNavigator", "WindowPointerEvents"),
                "Runtime/DisplayAndInput": ("ScreenCaptureUtility", "MouseUtility", "ResolutionUtility"),
                "Runtime/Messaging": ("Messenger",),
                "Runtime/Platform": ("WindowsProcessLauncher",),
                "Runtime/Inspector": ("ReadOnlyAttribute",),
                "Editor": ("ReadOnlyDrawer",),
            }
            core_scripts = {path.stem for path in (ROOT / "Scripts").rglob("*.cs")}
            for folder, names in groups.items():
                self.assertTrue((utilities / "Scripts" / (folder + ".meta")).is_file())
                for name in names:
                    script = utilities / "Scripts" / folder / (name + ".cs")
                    self.assertTrue(script.is_file(), script)
                    self.assertTrue(script.with_suffix(".cs.meta").is_file(), script)
                    self.assertNotIn(name, core_scripts)
            self.assertFalse((utilities / "Tests").exists())
            self.assertFalse((utilities / "Tests.meta").exists())
            self.assertTrue((samples / "Sample.Security/Scripts/Editor/SecurityAcceptanceSceneGenerator.cs").is_file())


if __name__ == "__main__":
    unittest.main()
