using System.Text.Json;
using System.Text.Json.Nodes;
using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Layers appsettings.json and appsettings.{Environment}.json the same way the .NET host does
    /// (later files override individual keys).
    /// </summary>
    public static class AppConfigurationLoader
    {
        private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

        /// <summary>Reads appsettings.json from <paramref name="baseDirectory"/> and, when it exists, appsettings.{<paramref name="environment"/>}.json over it. Missing files are skipped.</summary>
        public static AppConfiguration Load(string baseDirectory, string? environment)
        {
            var files = new List<string> { Path.Combine(baseDirectory, "appsettings.json") };
            if (!string.IsNullOrWhiteSpace(environment))
            {
                files.Add(Path.Combine(baseDirectory, $"appsettings.{environment}.json"));
            }

            return Merge(files.Where(File.Exists).Select(File.ReadAllText));
        }

        /// <summary>Merges JSON documents in order, later ones overriding individual keys (nested objects are merged key by key), into one configuration.</summary>
        public static AppConfiguration Merge(IEnumerable<string> jsonDocuments)
        {
            var merged = new JsonObject();
            foreach (var json in jsonDocuments)
            {
                if (JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) is JsonObject obj)
                {
                    MergeInto(merged, obj);
                }
            }

            return merged.Deserialize<AppConfiguration>(Options) ?? new AppConfiguration();
        }

        private static void MergeInto(JsonObject target, JsonObject source)
        {
            foreach (var (key, value) in source)
            {
                if (value is JsonObject child && target[key] is JsonObject existing)
                {
                    MergeInto(existing, child);
                }
                else
                {
                    target[key] = value?.DeepClone();
                }
            }
        }
    }
}
