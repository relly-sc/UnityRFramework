using System;
using System.IO;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using RFramework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityRFramework.Runtime;

namespace UnityRFramework.Editor.Tests
{
    /// <summary>只在独立临时目录模拟丢钥与重启，不读取或删除用户密钥。</summary>
    public sealed class StorageKeyLossTests
    {
        private string root;
        private GameObject owner;
        private StorageComponent component;
        private DefaultStorageHelper helper;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "UnityRFrameworkKeyLossTests", Guid.NewGuid().ToString("N"));
            CreateComponent();
        }

        [TearDown]
        public void TearDown()
        {
            RFrameworkModuleHost.StopAll();
            UnityEngine.Object.DestroyImmediate(owner);
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        [Test]
        public void BuildPreflightValidatesOnlyEncryptedScenesWithoutCreatingKeys()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                SceneManager.MoveGameObjectToScene(owner, scene);
                string path = Path.Combine(root, "SaveKey.bytes");
                SetField("defaultProtectionMode", StorageProtectionMode.None);
                Assert.IsNull(StorageKeyBuildValidator.CheckScene(scene, path));
                SetField("defaultProtectionMode", StorageProtectionMode.EncryptedAndAuthenticated);
                Assert.IsNotNull(StorageKeyBuildValidator.CheckScene(scene, path));
                Assert.IsFalse(File.Exists(path));
                byte[] invalid = ConfigKeyFile.Encode(new byte[32], 17);
                File.WriteAllBytes(path, invalid);
                Assert.IsNotNull(StorageKeyBuildValidator.CheckScene(scene, path));
                CollectionAssert.AreEqual(invalid, File.ReadAllBytes(path));
                File.WriteAllBytes(path, ProjectSaveKeyProvider.GenerateFile());
                Assert.IsNull(StorageKeyBuildValidator.CheckScene(scene, path));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RestartWithLostKeyDoesNotCreateSameKeyOrOverwriteSave(bool backupOnly)
        {
            component.SetProjectSaveKey(ProjectSaveKeyProvider.GenerateFile());
            Assert.IsTrue(component.SaveAsync("slot", "backup").GetAwaiter().GetResult().Succeeded);
            Assert.IsTrue(component.SaveAsync("slot", "primary").GetAwaiter().GetResult().Succeeded);
            if (backupOnly) File.Delete(Path.Combine(root, "Saves", "slot.save"));
            byte[] backup = File.ReadAllBytes(Path.Combine(root, "Saves", "slot.save.bak"));
            byte[] primary = backupOnly ? null : File.ReadAllBytes(Path.Combine(root, "Saves", "slot.save"));
            CreateComponent();

            Assert.Throws<RFrameworkException>(() => component.SetProjectSaveKey(null));
            Assert.IsNotEmpty(component.SaveKeyError);
            var load = backupOnly ? component.LoadBackupAsync<string>("slot") : component.LoadAsync<string>("slot");
            Assert.AreEqual(StorageExceptionReason.KeyUnavailable, load.GetAwaiter().GetResult().Reason);
            Assert.Throws<RFrameworkException>(() => component.SaveAsync("slot", "replacement", new StorageOptions()));
            Assert.Throws<RFrameworkException>(() => component.SaveAutoAsync("replacement"));
            CollectionAssert.AreEqual(backup, File.ReadAllBytes(Path.Combine(root, "Saves", "slot.save.bak")));
            if (primary != null) CollectionAssert.AreEqual(primary, File.ReadAllBytes(Path.Combine(root, "Saves", "slot.save")));
            else Assert.IsFalse(File.Exists(Path.Combine(root, "Saves", "slot.save")));
        }

        [Test]
        public void ProjectKeyReadsCopiedSaveAcrossInstallationsAndRejectsWrongKey()
        {
            string path = Path.Combine(root, "Resources", "UnityRFramework", "SaveKey.bytes");
            Assert.IsTrue(SaveKeyFileGenerator.TryCreate(path));
            byte[] file = File.ReadAllBytes(path);
            Assert.IsFalse(SaveKeyFileGenerator.TryCreate(path));
            CollectionAssert.AreEqual(file, File.ReadAllBytes(path));
            component.SetProjectSaveKey(file);
            Array.Clear(file, 0, file.Length);
            Assert.AreEqual(ProjectSaveKeyProvider.KeyId, component.CreateDefaultOptions().KeyId);
            Assert.IsTrue(component.SaveAutoAsync("private-progress").GetAwaiter().GetResult().Succeeded);
            string source = Path.Combine(root, "Saves", "auto.save");
            byte[] encrypted = File.ReadAllBytes(source);
            StringAssert.DoesNotContain("private-progress", Encoding.UTF8.GetString(encrypted));
            CreateComponent();
            string destination = Path.Combine(root, "OtherInstallation");
            helper.Initialize(destination);
            File.Copy(source, Path.Combine(destination, "auto.save"));
            component.SetProjectSaveKey(File.ReadAllBytes(path));
            Assert.AreEqual("private-progress", component.LoadAsync<string>("auto").GetAwaiter().GetResult().Data);

            component.SetProjectSaveKey(ProjectSaveKeyProvider.GenerateFile());
            Assert.AreEqual(StorageExceptionReason.AuthenticationFailed,
                component.LoadAsync<string>("auto").GetAwaiter().GetResult().Reason);
            component.SetProjectSaveKey(File.ReadAllBytes(path));
            encrypted[encrypted.Length - 1] ^= 1;
            File.WriteAllBytes(Path.Combine(destination, "auto.save"), encrypted);
            Assert.AreEqual(StorageExceptionReason.AuthenticationFailed,
                component.LoadAsync<string>("auto").GetAwaiter().GetResult().Reason);
        }

        [Test]
        public void ReplaceKeyPreservesOriginalAndOnlyOldKeyCanReadPreviousSave()
        {
            string path = Path.Combine(root, "SaveKey.bytes");
            string backup = Path.Combine(root, "previous.bytes");
            Assert.IsTrue(SaveKeyFileGenerator.TryCreate(path));
            byte[] previous = File.ReadAllBytes(path);
            component.SetProjectSaveKey(previous);
            Assert.IsTrue(component.SaveAutoAsync("progress").GetAwaiter().GetResult().Succeeded);
            string save = Path.Combine(root, "Saves", "auto.save");
            byte[] encrypted = File.ReadAllBytes(save);

            Assert.IsTrue(SaveKeyFileGenerator.TryReplace(path, () => backup));
            byte[] current = File.ReadAllBytes(path);
            Assert.IsTrue(ProjectSaveKeyProvider.IsValidFile(current));
            Assert.IsTrue(previous.AsSpan().SequenceEqual(File.ReadAllBytes(backup)));
            component.SetProjectSaveKey(current);
            Assert.AreEqual(StorageExceptionReason.AuthenticationFailed,
                component.LoadAsync<string>("auto").GetAwaiter().GetResult().Reason);
            component.SetProjectSaveKey(File.ReadAllBytes(backup));
            Assert.AreEqual("progress", component.LoadAsync<string>("auto").GetAwaiter().GetResult().Data);
            CollectionAssert.AreEqual(encrypted, File.ReadAllBytes(save));
            Assert.IsEmpty(Directory.GetFiles(root, "*~"));
        }

        [Test]
        public void CancelOrFailedBackupLeavesBothKeysUnchanged()
        {
            string path = Path.Combine(root, "SaveKey.bytes");
            string existing = Path.Combine(root, "previous.bytes");
            SaveKeyFileGenerator.TryCreate(path);
            SaveKeyFileGenerator.TryCreate(existing);
            byte[] original = File.ReadAllBytes(path);
            byte[] other = File.ReadAllBytes(existing);

            Assert.IsFalse(SaveKeyFileGenerator.TryReplace(path, () => null));
            Assert.IsFalse(SaveKeyFileGenerator.TryReplace(path, () => string.Empty));
            Assert.Throws<IOException>(() => SaveKeyFileGenerator.TryReplace(path, () => existing));
            Assert.Throws<IOException>(() => SaveKeyFileGenerator.TryReplace(path,
                () => Path.Combine(Application.dataPath, "..", "Docs", Guid.NewGuid().ToString("N"), "backup.bytes")));
            Assert.Catch<IOException>(() => SaveKeyFileGenerator.TryReplace(path,
                () => Path.Combine(root, "absent", "backup.bytes")));
            Assert.IsTrue(original.AsSpan().SequenceEqual(File.ReadAllBytes(path)));
            Assert.IsTrue(other.AsSpan().SequenceEqual(File.ReadAllBytes(existing)));
            Assert.AreEqual(2, Directory.GetFiles(root).Length);
        }

        [Test]
        public void InvalidOrExternallyChangedKeyCannotBeReplaced()
        {
            string path = Path.Combine(root, "SaveKey.bytes");
            string backup = Path.Combine(root, "previous.bytes");
            Assert.Throws<FileNotFoundException>(() => SaveKeyFileGenerator.TryReplace(path, () => backup));
            File.WriteAllBytes(path, new byte[32]);
            Assert.Throws<IOException>(() => SaveKeyFileGenerator.TryReplace(path, () => backup));
            Assert.IsFalse(File.Exists(backup));
            File.WriteAllBytes(path, ProjectSaveKeyProvider.GenerateFile());
            byte[] changed = ProjectSaveKeyProvider.GenerateFile();
            Assert.Throws<IOException>(() => SaveKeyFileGenerator.TryReplace(path, () =>
            {
                File.WriteAllBytes(path, changed);
                return backup;
            }));
            Assert.IsTrue(changed.AsSpan().SequenceEqual(File.ReadAllBytes(path)));
            Assert.IsEmpty(Directory.GetFiles(root, "*~"));
        }

#if UNITY_EDITOR_WIN
        [Test]
        public void LockedProjectKeyKeepsOriginalAndVerifiedBackupWithoutTemporaryFile()
        {
            string path = Path.Combine(root, "SaveKey.bytes");
            string backup = Path.Combine(root, "previous.bytes");
            SaveKeyFileGenerator.TryCreate(path);
            byte[] original = File.ReadAllBytes(path);
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Assert.Catch<IOException>(() => SaveKeyFileGenerator.TryReplace(path, () => backup));
            }
            Assert.IsTrue(original.AsSpan().SequenceEqual(File.ReadAllBytes(path)));
            Assert.IsTrue(original.AsSpan().SequenceEqual(File.ReadAllBytes(backup)));
            Assert.IsEmpty(Directory.GetFiles(root, "*~"));
        }
#endif

        [Test]
        public void RecoveredEncryptedAutoSaveKeepsGoodBackupThenRotatesNormally()
        {
            component.SetProjectSaveKey(ProjectSaveKeyProvider.GenerateFile());
            SetField("defaultCompressionMode", StorageCompressionMode.GZip);
            Assert.IsTrue(component.SaveAutoAsync("good").GetAwaiter().GetResult().Succeeded);
            Assert.IsTrue(component.SaveAutoAsync("latest").GetAwaiter().GetResult().Succeeded);
            string path = Path.Combine(root, "Saves", "auto.save");
            byte[] goodBackup = File.ReadAllBytes(path + ".bak");
            byte[] damaged = File.ReadAllBytes(path);
            damaged[damaged.Length - 1] ^= 1;
            File.WriteAllBytes(path, damaged);
            var loaded = component.LoadAsync<string>("auto").GetAwaiter().GetResult();
            Assert.IsTrue(loaded.RecoveredFromBackup);
            Assert.AreEqual("good", loaded.Data);
            CollectionAssert.AreEqual(damaged, File.ReadAllBytes(path));
            Assert.IsTrue(component.SaveAutoAsync("restored").GetAwaiter().GetResult().Succeeded);
            CollectionAssert.AreEqual(goodBackup, File.ReadAllBytes(path + ".bak"));
            Assert.AreEqual("good", component.LoadBackupAsync<string>("auto").GetAwaiter().GetResult().Data);
            Assert.IsTrue(component.SaveAutoAsync("next").GetAwaiter().GetResult().Succeeded);
            Assert.AreEqual("restored", component.LoadBackupAsync<string>("auto").GetAwaiter().GetResult().Data);
            Assert.AreEqual(2, Directory.GetFiles(Path.GetDirectoryName(path)).Length);
        }

        [Test]
        public void MissingOrDamagedProjectKeyBlocksSavesAndCannotReplaceOriginalFile()
        {
            string path = Path.Combine(root, "SaveKey.bytes");
            byte[] file = ProjectSaveKeyProvider.GenerateFile();
            component.SetProjectSaveKey(file);
            Assert.IsTrue(component.SaveAsync("slot", "valid").GetAwaiter().GetResult().Succeeded);
            string save = Path.Combine(root, "Saves", "slot.save");
            byte[] original = File.ReadAllBytes(save);
            file[10] ^= 1;
            File.WriteAllBytes(path, file);
            Assert.IsFalse(SaveKeyFileGenerator.TryCreate(path));
            CollectionAssert.AreEqual(file, File.ReadAllBytes(path));
            foreach (byte[] bad in new byte[][] { null, file, new byte[32] })
            {
                Assert.Throws<RFrameworkException>(() => component.SetProjectSaveKey(bad));
                Assert.IsNotEmpty(component.SaveKeyError);
                Assert.AreEqual(StorageExceptionReason.KeyUnavailable,
                    component.LoadAsync<string>("slot").GetAwaiter().GetResult().Reason);
                Assert.Throws<RFrameworkException>(() => component.SaveAutoAsync("new"));
                Assert.Throws<RFrameworkException>(() => component.SaveAsync("slot", "new",
                    new StorageOptions { ProtectionMode = StorageProtectionMode.None }));
            }
            CollectionAssert.AreEqual(original, File.ReadAllBytes(save));
        }

        [Test]
        public void ProjectKeyRejectsContentKeysAndCannotBeRegisteredForBundles()
        {
            var provider = new ProjectSaveKeyProvider(ProjectSaveKeyProvider.GenerateFile());
            Assert.IsFalse(provider.TryGetKey(ConfigKeyFile.DefaultKeyId, out _));
            Assert.IsFalse(provider.TryGetKey("SaveKey", out _));
            Assert.Throws<RFrameworkException>(() => RuntimeKeyProviderRegistry.ConfigureContentKeys(provider));
            Assert.IsFalse(ProjectSaveKeyProvider.IsValidFile(ConfigKeyFile.Encode(new byte[32], 17)));
            Assert.Throws<RFrameworkException>(() => ConfigKeyFile.Decode(ProjectSaveKeyProvider.GenerateFile()));
        }

        [Test]
        public void PartialOptionsRetainProtectionCompressionAndBackupDefaults()
        {
            component.SetProjectSaveKey(ProjectSaveKeyProvider.GenerateFile());
            SetField("defaultCompressionMode", StorageCompressionMode.GZip);
            SetField("defaultVersion", 2);
            SetField("createBackupByDefault", false);
            var partial = new StorageOptions { Version = 2 };
            StorageOptions copy = component.CreateDefaultOptions();
            copy.ProtectionMode = StorageProtectionMode.None;
            Assert.AreEqual(StorageProtectionMode.EncryptedAndAuthenticated, component.CreateDefaultOptions().ProtectionMode);
            Assert.IsTrue(component.SaveAsync("slot", "first", partial).GetAwaiter().GetResult().Succeeded);
            var loaded = component.LoadAsync<string>("slot").GetAwaiter().GetResult();
            Assert.IsTrue(loaded.Succeeded, loaded.Message);
            Assert.AreEqual("first", loaded.Data);
            Assert.AreEqual(StorageProtectionMode.None, partial.ProtectionMode);
            Assert.IsTrue(component.SaveAsync("slot", "second", partial).GetAwaiter().GetResult().Succeeded);
            Assert.IsFalse(File.Exists(Path.Combine(root, "Saves", "slot.save.bak")));
            var plain = new StorageOptions { ProtectionMode = StorageProtectionMode.None };
            Assert.AreEqual(StorageExceptionReason.ProtectionModeMismatch,
                component.LoadAsync<string>("slot", plain).GetAwaiter().GetResult().Reason);
            Assert.IsTrue(component.SaveAutoAsync("first", partial).GetAwaiter().GetResult().Succeeded);
            Assert.IsTrue(component.SaveAutoAsync("second", new StorageOptions { CreateBackup = true })
                .GetAwaiter().GetResult().Succeeded);
            Assert.AreEqual("first", component.LoadBackupAsync<string>(StorageSlotNames.AutoSave,
                new StorageOptions { RecoverFromBackup = false }).GetAwaiter().GetResult().Data);
        }

        private sealed class TextSerializer : IStorageSerializer
        {
            public byte[] Serialize<T>(T data) => Encoding.UTF8.GetBytes((string)(object)data);
            public T Deserialize<T>(byte[] data) => (T)(object)Encoding.UTF8.GetString(data);
        }

        private void CreateComponent()
        {
            RFrameworkModuleHost.StopAll();
            if (owner != null) UnityEngine.Object.DestroyImmediate(owner);
            owner = new GameObject("StorageKeyLossTest");
            owner.SetActive(false);
            component = owner.AddComponent<StorageComponent>();
            helper = owner.AddComponent<DefaultStorageHelper>();
            string saves = Path.Combine(root, "Saves");
            helper.Initialize(saves);
            var module = RFrameworkModuleHost.Get<IStorageModule>();
            module.SetSerializer(new TextSerializer());
            SetField("storageModule", module);
            SetField("<StorageRootPath>k__BackingField", saves);
            SetField("defaultProtectionMode", StorageProtectionMode.EncryptedAndAuthenticated);
            component.SetHelper(helper);
        }

        private void SetField(string name, object value) => typeof(StorageComponent)
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(component, value);
    }
}
