using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

using ClassIsland.Core;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Models.Automation.Triggers;
using ClassIsland.Services.Automation.Triggers;
using ClassIsland.Shared;

namespace ClassIsland.Services.Automation;

/// <summary>
/// 插件变更监视器：把「本次启动时的插件列表」与上次启动的快照对比，
/// 得出安装/卸载/启用/禁用等变化，供「插件变更时」触发器在加载时消费。
/// 同时提供运行期事件（如安装新插件后立即通知）。
/// </summary>
internal static class PluginChangeMonitor
{
    private static readonly string SnapshotPath =
        Path.Combine(CommonDirectories.AppConfigPath, "ForkPluginSnapshot.json");

    private static readonly object Gate = new();
    private static List<PluginChangeInfo> _pendingChanges = new();
    private static bool _initialized;

    /// <summary>本次启动检测到、尚未被触发器读取的变更。</summary>
    public static IReadOnlyList<PluginChangeInfo> PendingChanges
    {
        get
        {
            lock (Gate)
            {
                return _pendingChanges.ToList();
            }
        }
    }

    /// <summary>运行期发生插件变化时触发。</summary>
    public static event EventHandler<PluginChangeInfo>? Changed;

    /// <summary>在插件加载完成后调用一次：与上次快照比对并写回新快照。</summary>
    public static void Initialize()
    {
        lock (Gate)
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            try
            {
                var current = CollectCurrent();
                var previous = ReadSnapshot();
                if (previous != null)
                {
                    _pendingChanges = Diff(previous, current);
                }

                WriteSnapshot(current);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[插件变更] 初始化失败：{ex}");
            }
        }
    }

    /// <summary>运行期通知一次插件变化。</summary>
    public static void Notify(PluginChangeInfo change)
    {
        try
        {
            Changed?.Invoke(null, change);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[插件变更] 通知失败：{ex}");
        }
    }

    private static Dictionary<string, SnapshotEntry> CollectCurrent()
    {
        var result = new Dictionary<string, SnapshotEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var info in IPluginService.LoadedPluginsInternal)
        {
            var id = info.Manifest.Id;
            if (string.IsNullOrWhiteSpace(id))
            {
                continue;
            }

            result[id] = new SnapshotEntry
            {
                Id = id,
                Name = info.Manifest.Name,
                Version = info.Manifest.Version ?? "",
                Enabled = info.IsEnabled
            };
        }

        return result;
    }

    private static Dictionary<string, SnapshotEntry>? ReadSnapshot()
    {
        try
        {
            if (!File.Exists(SnapshotPath))
            {
                return null;
            }

            var json = File.ReadAllText(SnapshotPath);
            var entries = JsonSerializer.Deserialize<List<SnapshotEntry>>(json);
            if (entries == null)
            {
                return null;
            }

            var dict = new Dictionary<string, SnapshotEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in entries)
            {
                if (!string.IsNullOrWhiteSpace(entry.Id))
                {
                    dict[entry.Id] = entry;
                }
            }

            return dict;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[插件变更] 读取快照失败：{ex.Message}");
            return null;
        }
    }

    private static void WriteSnapshot(Dictionary<string, SnapshotEntry> current)
    {
        var dir = Path.GetDirectoryName(SnapshotPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var json = JsonSerializer.Serialize(current.Values.ToList(), new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(SnapshotPath, json);
    }

    private static List<PluginChangeInfo> Diff(
        Dictionary<string, SnapshotEntry> previous,
        Dictionary<string, SnapshotEntry> current)
    {
        var changes = new List<PluginChangeInfo>();

        foreach (var (id, entry) in current)
        {
            if (!previous.TryGetValue(id, out var old))
            {
                changes.Add(new PluginChangeInfo
                {
                    PluginId = id,
                    PluginName = entry.Name,
                    Kind = 1,
                    Description = old == null ? "安装了新插件" : "插件版本更新"
                });
                continue;
            }

            if (!old.Enabled && entry.Enabled)
            {
                changes.Add(new PluginChangeInfo
                {
                    PluginId = id,
                    PluginName = entry.Name,
                    Kind = 3,
                    Description = "插件已启用"
                });
            }
            else if (old.Enabled && !entry.Enabled)
            {
                changes.Add(new PluginChangeInfo
                {
                    PluginId = id,
                    PluginName = entry.Name,
                    Kind = 4,
                    Description = "插件已禁用"
                });
            }

            if (!string.Equals(old.Version, entry.Version, StringComparison.OrdinalIgnoreCase))
            {
                changes.Add(new PluginChangeInfo
                {
                    PluginId = id,
                    PluginName = entry.Name,
                    Kind = 1,
                    Description = $"插件版本由 {old.Version} 更新为 {entry.Version}"
                });
            }
        }

        foreach (var (id, old) in previous)
        {
            if (!current.ContainsKey(id))
            {
                changes.Add(new PluginChangeInfo
                {
                    PluginId = id,
                    PluginName = old.Name,
                    Kind = 2,
                    Description = "插件已卸载"
                });
            }
        }

        return changes;
    }

    private sealed class SnapshotEntry
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Version { get; set; } = "";
        public bool Enabled { get; set; } = true;
    }
}
