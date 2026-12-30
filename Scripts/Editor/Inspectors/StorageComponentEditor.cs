#if UNITY_EDITOR

using System;
using System.IO;
using RFramework;
using UnityEditor;
using UnityEngine;
using UnityRFramework.Runtime;

namespace UnityRFramework.Editor
{
    /// <summary>StorageComponent 自定义 Inspector。</summary>
    [CustomEditor(typeof(Runtime.StorageComponent))]
    public sealed class StorageComponentEditor : UnityRFrameworkComponentEditorBase
    {
        private static readonly string[] ProtectionChoices =
        {
            "不加密", "项目级加密"
        };

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            SerializedProperty helper = serializedObject.FindProperty("storageHelperTypeName");
            helper.stringValue = ComponentEditorUtility.HelperTypePopup(
                "Storage Helper", helper.stringValue, typeof(Runtime.StorageHelperBase));

            SerializedProperty serializer = serializedObject.FindProperty(
                "storageSerializerTypeName");
            serializer.stringValue = ComponentEditorUtility.HelperTypePopup(
                "Storage Serializer", serializer.stringValue, typeof(IStorageSerializer));
            EditorGUILayout.PropertyField(
                serializedObject.FindProperty("storageDirectoryName"),
                new GUIContent("存档目录", "Application.persistentDataPath 下的相对目录。"));
            EditorGUILayout.PropertyField(
                serializedObject.FindProperty("defaultVersion"),
                new GUIContent("默认存档版本"));
            EditorGUILayout.PropertyField(
                serializedObject.FindProperty("defaultCompressionMode"),
                new GUIContent("默认压缩"));
            SerializedProperty protectionMode = serializedObject.FindProperty("defaultProtectionMode");
            protectionMode.intValue = EditorGUILayout.Popup("默认数据保护", protectionMode.intValue, ProtectionChoices);
            if (protectionMode.intValue == (int)StorageProtectionMode.EncryptedAndAuthenticated)
                DrawProjectKey();

            EditorGUILayout.PropertyField(
                serializedObject.FindProperty("createBackupByDefault"),
                new GUIContent("默认创建备份"));
            EditorGUILayout.PropertyField(
                serializedObject.FindProperty("recoverFromBackupByDefault"),
                new GUIContent("默认从备份恢复"));

            serializedObject.ApplyModifiedProperties();
            DrawRuntimeInformation();
        }

        private static void DrawProjectKey()
        {
            EditorGUILayout.HelpBox(
                "项目密钥随包分发，只防普通查看和修改，不绑定设备。升级和换机构建请沿用原文件；"
                + "升级前先用旧版和原密钥迁出旧安装级存档。\n" + SaveKeyFileGenerator.DefaultPath, MessageType.Info);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (!File.Exists(SaveKeyFileGenerator.DefaultPath))
                {
                    EditorGUILayout.HelpBox("缺少 SaveKey.bytes。已有存档请恢复原密钥，不要重新生成。", MessageType.Warning);
                    if (GUILayout.Button("首次生成 SaveKey.bytes"))
                        SaveKeyFileGenerator.GenerateDefault();
                    return;
                }

                TextAsset asset = AssetDatabase.LoadAssetAtPath<TextAsset>(SaveKeyFileGenerator.DefaultPath);
                byte[] bytes = asset != null ? asset.bytes : null;
                bool valid = ProjectSaveKeyProvider.IsValidFile(bytes);
                if (bytes != null) Array.Clear(bytes, 0, bytes.Length);
                if (!valid)
                {
                    EditorGUILayout.HelpBox("项目存档密钥文件无效，请恢复原文件。", MessageType.Error);
                    return;
                }

                if (GUILayout.Button(new GUIContent("更换 SaveKey.bytes", "先备份旧密钥。更换后旧加密存档无法直接读取。")))
                    SaveKeyFileGenerator.ReplaceDefault();
            }
        }
    }
}

#endif
