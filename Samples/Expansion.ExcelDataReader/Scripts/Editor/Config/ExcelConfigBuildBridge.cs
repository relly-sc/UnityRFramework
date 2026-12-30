using UnityRFramework.Editor;

namespace UnityRFramework.Expansion
{
    /// <summary>供核心构建步骤在可选导入本扩展时调用。</summary>
    public static class ExcelConfigBuildBridge
    {
        public static void Validate(ConfigPipelineOptions source)
        {
            ExcelConfigExportService.Validate(CreateOptions(source));
        }

        public static int Export(ConfigPipelineOptions source)
        {
            var options = CreateOptions(source);
            ExcelConfigExportService.BuildSchemas(new[] { options.SourceDirectory }, options, out var schemas);
            return ConfigPipelineService.ExportConfigTables(source, schemas).WrittenFileCount;
        }

        private static ExcelConfigExportOptions CreateOptions(ConfigPipelineOptions source)
        {
            return new ExcelConfigExportOptions
            {
                SourceDirectory = source.ConfigSourceDirectory,
                OutputDirectory = source.ConfigOutputDirectory,
                GenerateCode = true,
                GeneratedCodeDirectory = source.GeneratedCodeDirectory,
                GeneratedNamespace = source.GeneratedNamespace,
            };
        }
    }
}
