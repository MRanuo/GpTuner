using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using SharpPluginLoader.Core;

namespace GpTuner
{
    /// <summary>
    /// Own config store.
    ///
    /// SharpPluginLoader's ConfigManager saves configs through an IConfig-typed reference, so
    /// System.Text.Json only writes the interface members (Name/Version) and silently throws
    /// every other setting away on plugin unload. We therefore read/write our own file.
    /// </summary>
    public static class ConfigStore
    {
        private static readonly JsonSerializerOptions ReadOptions = new JsonSerializerOptions
        {
            AllowTrailingCommas = true,
            ReadCommentHandling = JsonCommentHandling.Skip
        };

        private static readonly JsonSerializerOptions WriteOptions = new JsonSerializerOptions
        {
            WriteIndented = true
        };

        public static string Directory
        {
            get
            {
                try
                {
                    var loc = typeof(ConfigStore).Assembly.Location;
                    var dir = System.IO.Path.GetDirectoryName(loc);
                    if (!string.IsNullOrEmpty(dir))
                        return dir;
                }
                catch (Exception)
                {
                    // ignored, fall through
                }
                return ".";
            }
        }

        public static string Path => System.IO.Path.Combine(Directory, "GpTuner.settings.json");

        public static GpTunerConfig Load()
        {
            try
            {
                if (File.Exists(Path))
                {
                    var json = File.ReadAllText(Path);
                    var config = JsonSerializer.Deserialize<GpTunerConfig>(json, ReadOptions);
                    if (config != null)
                    {
                        Log.Info($"[GpTuner] config loaded from {Path}");
                        return config;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error($"[GpTuner] config load failed ({e.Message}), using defaults");
            }

            var defaults = new GpTunerConfig();
            Save(defaults);
            return defaults;
        }

        public static void Save(GpTunerConfig config)
        {
            try
            {
                File.WriteAllText(Path, JsonSerializer.Serialize(config, WriteOptions));
            }
            catch (Exception e)
            {
                Log.Error($"[GpTuner] config save failed: {e.Message}");
            }
        }
    }

    /// <summary>
    /// Appends every observed (action -> animation) pair to a file next to the plugin, so the
    /// mapping survives log rotation and can be read after the game closes.
    /// </summary>
    public static class ActionLog
    {
        private static readonly HashSet<string> Seen = new HashSet<string>();
        private static readonly object Lock = new object();

        public static string Path => System.IO.Path.Combine(ConfigStore.Directory, "GpTuner.actions.txt");

        public static void Write(string line)
        {
            lock (Lock)
            {
                if (!Seen.Add(line))
                    return;

                try
                {
                    File.AppendAllText(Path, line + Environment.NewLine);
                }
                catch (Exception e)
                {
                    Log.Error($"[GpTuner] action log write failed: {e.Message}");
                }
            }
        }
    }

    /// <summary>Every resource the game loads (path + DTI), to find data files such as the weapon params.</summary>
    public static class ResourceLog
    {
        private static readonly HashSet<string> Seen = new HashSet<string>();
        private static readonly object Lock = new object();

        public static string Path => System.IO.Path.Combine(ConfigStore.Directory, "GpTuner.resources.txt");

        public static void Write(string line)
        {
            lock (Lock)
            {
                if (!Seen.Add(line))
                    return;

                try
                {
                    File.AppendAllText(Path, line + Environment.NewLine);
                }
                catch (Exception e)
                {
                    Log.Error($"[GpTuner] resource log write failed: {e.Message}");
                }
            }
        }
    }
}
