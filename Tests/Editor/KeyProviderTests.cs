using System;
using System.IO;
using NUnit.Framework;
using RFramework;
using UnityEngine;
using UnityRFramework.Runtime;

namespace UnityRFramework.Editor.Tests
{
    /// <summary>配置密钥文件与资源包密钥注册测试。</summary>
    public sealed class KeyProviderTests
    {
        [Test]
        public void FirstGenerationPreservesExistingConfigKeyFile()
        {
            string path = ConfigKeyFileGenerator.DefaultPath;
            if (!File.Exists(path)) Assert.Ignore("项目尚未生成 ConfigKey.bytes。");
            byte[] original = File.ReadAllBytes(path);
            Assert.IsFalse(ConfigKeyFileGenerator.Generate(path));
            CollectionAssert.AreEqual(original, File.ReadAllBytes(path));
            Assert.Throws<ArgumentException>(() =>
                ConfigKeyFileGenerator.Generate("Assets/ConfigSource/ConfigKey.bytes"));
        }

        [Test]
        public void FixedConfigKeyResourceMatchesExporterFile()
        {
            string path = ConfigKeyFileGenerator.DefaultPath;
            if (!File.Exists(path)) Assert.Ignore("项目尚未生成 ConfigKey.bytes。");

            TextAsset resource = Resources.Load<TextAsset>(ConfigKeyFile.DefaultKeyResourcePath);
            Assert.NotNull(resource);
            byte[] exportKey = ConfigKeyFile.Decode(File.ReadAllBytes(path));
            byte[] runtimeKey = ConfigKeyFile.Decode(resource.bytes);
            try
            {
                CollectionAssert.AreEqual(exportKey, runtimeKey);
                Assert.DoesNotThrow(() => ConfigProtectionExporter.Create(
                    new ConfigPipelineOptions
                    {
                        ConfigBinaryProtection = ConfigProtectionMode.EncryptedAndAuthenticated
                    },
                    null));
            }
            finally
            {
                Array.Clear(exportKey, 0, exportKey.Length);
                Array.Clear(runtimeKey, 0, runtimeKey.Length);
            }
        }

        [Test]
        public void ConfigKeyFileRoundTripsAndRejectsTampering()
        {
            byte[] expected = CreateKey(23);
            byte[] file = ConfigKeyFile.Encode(expected, 91);
            byte[] actual = ConfigKeyFile.Decode(file);
            CollectionAssert.AreEqual(expected, actual);

            file[12] ^= 1;
            Assert.Throws<RFrameworkException>(() => ConfigKeyFile.Decode(file));
            Array.Clear(expected, 0, expected.Length);
            Array.Clear(actual, 0, actual.Length);
        }

        [Test]
        public void ContentKeyRegistryReturnsConfiguredProvider()
        {
            var provider = new StaticKeyProvider("ContentKey", CreateKey(51));
            try
            {
                RuntimeKeyProviderRegistry.ConfigureContentKeys(provider);

                Assert.IsTrue(RuntimeKeyProviderRegistry.TryGetContentKeys(
                    out IKeyProvider registered));
                Assert.AreSame(provider, registered);
            }
            finally
            {
                RuntimeKeyProviderRegistry.ResetContentKeys();
            }
        }

        private static byte[] CreateKey(byte seed)
        {
            byte[] key = new byte[32];
            for (int i = 0; i < key.Length; i++) key[i] = (byte)(seed + i);
            return key;
        }

        private sealed class StaticKeyProvider : IKeyProvider
        {
            private readonly string keyId;
            private readonly byte[] key;

            public StaticKeyProvider(string keyId, byte[] key)
            {
                this.keyId = keyId;
                this.key = key;
            }

            public bool TryGetKey(string requestedKeyId, out byte[] result)
            {
                if (!string.Equals(keyId, requestedKeyId, StringComparison.Ordinal))
                {
                    result = null;
                    return false;
                }

                result = (byte[])key.Clone();
                return true;
            }
        }
    }
}
