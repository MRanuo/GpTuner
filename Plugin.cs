using System;
using System.Collections.Generic;
using ImGuiNET;
using SharpPluginLoader.Core;
using SharpPluginLoader.Core.Actions;
using SharpPluginLoader.Core.Resources;
using SharpPluginLoader.Core.Resources.Animation;
using SharpPluginLoader.Core.Entities;

namespace GpTuner
{
    /// <summary>
    /// GP Tuner - charge blade guard point window editor.
    ///
    /// A guard point is the span where a motion's timeline carries the guard bit
    /// (mFlag1 bit28). Two keyframes bound that span: the one that turns the bit on and the one that
    /// turns it off. This plugin only moves their frame numbers; it never touches any state bit.
    ///
    /// The motion list is loaded through the game's resource manager by path, so nothing has to be
    /// equipped and no quest has to be entered. Baselines come from the dumped table and never from
    /// current memory, so applying an offset twice cannot accumulate and Restore always has a target.
    /// </summary>
    public class Plugin : IPlugin
    {
        public string Name => "GP Tuner";
        public string Author => "YG";

        private GpTunerConfig _config = null!;

        /// <summary>Motion list of the charge blade, held for the plugin lifetime.</summary>
        private MotionList? _lmt;

        private bool _dirty;
        private bool _confirmScan;
        private string _status = "starting";

        private readonly Dictionary<int, WindowEditor.Resolved> _preview = new();

        private const string ChargeBladeKey = "cb";

        // ------------------------------------------------------------------ lifecycle

        public void OnLoad()
        {
            try
            {
                _config = ConfigStore.Load();
                _config.Tables ??= new List<MotionTable>();
                _config.Windows ??= new List<GpWindow>();

                FilterToChargeBlade();
                EnsureDefaultNames();

                Log.Info($"[GpTuner] loaded: enabled={_config.Enabled} " +
                         $"tables={_config.Tables.Count} windows={_config.Windows.Count}");

                TryLoadChargeBlade();
                ApplyAll();
            }
            catch (Exception e)
            {
                Log.Error($"[GpTuner] OnLoad failed: {e}");
            }
        }

        public void OnUnload()
        {
            try
            {
                RestoreAll(saveConfig: false);
            }
            catch (Exception e)
            {
                Log.Error($"[GpTuner] OnUnload failed: {e}");
            }
        }

        // --------------------------------------------------------------------- update

        public void OnUpdate(float deltaTime)
        {
            try
            {
                MotionPreview.Update(deltaTime);

                if (!_dirty)
                    return;

                _dirty = false;
                ApplyAll();
            }
            catch (Exception e)
            {
                Log.Error($"[GpTuner] OnUpdate failed: {e.Message}");
            }
        }

        public void OnPlayerAction(Player player, ref ActionInfo action)
        {
            // Charge blade guard points are purely timeline driven; no action hook needed.
        }

        // ---------------------------------------------------------------------- loading

        private void TryLoadChargeBlade()
        {
            if (_lmt != null && _lmt.Instance != 0)
                return;

            try
            {
                _lmt = LmtPathLoader.TryLoadChargeBlade();
            }
            catch (Exception e)
            {
                Log.Error($"[GpTuner] LMT load failed: {e.Message}");
                _lmt = null;
            }
        }

        private static bool LmtAlive(MotionList? lmt) => lmt != null && lmt.Instance != 0;

        // ----------------------------------------------------------------------- tables

        private MotionTable? TableFor(int motionId)
        {
            foreach (var t in _config.Tables)
            {
                if (t.MotionId == motionId)
                    return t;
            }

            return null;
        }

        /// <summary>
        /// Drops windows that came from a different weapon in an older config. The charge blade
        /// edition keeps no weapon key in its window entries, so anything that is not a charge
        /// blade motion (the charge blade motion list has 464 motions at most) is removed.
        /// </summary>
        private void FilterToChargeBlade()
        {
            _config.Windows.RemoveAll(w =>
                !string.Equals(w.WeaponKey, "cb", StringComparison.OrdinalIgnoreCase));
            _config.Tables.RemoveAll(t =>
                !string.Equals(t.WeaponKey, "cb", StringComparison.OrdinalIgnoreCase));
        }

        private void EnsureDefaultNames()
        {
            foreach (var win in _config.Windows)
            {
                if (!string.IsNullOrEmpty(win.DefaultName))
                    continue;

                win.DefaultName = ChargeBladeNames.TryGetValue(win.MotionId, out var n)
                    ? n
                    : $"MOTION_{win.MotionId}";
            }
        }

        private static readonly Dictionary<int, string> ChargeBladeNames = new()
        {
            [107] = "GUARD_RELATED_107",
            [123] = "AXE_ATTACK_123",
            [124] = "AXE_ATTACK_124",
            [125] = "AXE_ATTACK_125",
            [126] = "AXE_ATTACK_126",
            [130] = "GUARD_COUNTER_130",
            [161] = "MORPH_161",
            [162] = "GUARD_TO_AXE_SLASH",
            [180] = "ATTACK_180",
            [250] = "ATTACK_250",
            [340] = "ATTACK_340",
        };

        /// <summary>
        /// Rebuilds the window table from the charge blade motion list: scans mFlag1 bit28 and
        /// creates a window (plus its vanilla baseline) for every closed span it finds.
        /// </summary>
        private void BuildWindowsFromScan()
        {
            if (!LmtAlive(_lmt))
            {
                _status = "motion list not loaded";
                return;
            }

            try
            {
                var hits = GpScanner.Scan(_lmt!.Instance, 1, 28);

                // Drop everything first so a re-scan does not leave stale entries behind.
                _config.Tables.Clear();
                _config.Windows.Clear();

                foreach (var h in hits)
                {
                    _config.Tables.Add(new MotionTable
                    {
                        MotionId = h.MotionId,
                        Frames = h.Frames,
                        OpenIdx = h.OpenIdx,
                        CloseIdx = h.CloseIdx,
                        VanillaStart = h.Start,
                        VanillaEnd = h.End,
                    });

                    _config.Windows.Add(new GpWindow
                    {
                        MotionId = h.MotionId,
                        Name = ChargeBladeNames.TryGetValue(h.MotionId, out var n) ? n : $"MOTION_{h.MotionId}",
                        DefaultName = ChargeBladeNames.TryGetValue(h.MotionId, out var n2) ? n2 : $"MOTION_{h.MotionId}",
                        Enabled = true,
                    });
                }

                FilterToChargeBlade();
                EnsureDefaultNames();
                ConfigStore.Save(_config);
                _status = $"scanned: {hits.Count} guard point window(s)";
            }
            catch (Exception e)
            {
                _status = $"scan failed: {e.Message}";
                Log.Error($"[GpTuner] BuildWindowsFromScan failed: {e}");
            }
        }

        // ----------------------------------------------------------------------- apply

        private void ApplyAll()
        {
            try
            {
                if (!LmtAlive(_lmt))
                {
                    _status = "motion list not loaded";
                    return;
                }

                if (!_config.Enabled)
                {
                    RefreshPreview();
                    _status = "disabled (read-only, no writes)";
                    return;
                }

                int applied = 0, failed = 0;

                foreach (var win in _config.Windows)
                {
                    var table = TableFor(win.MotionId);
                    if (table == null)
                    {
                        failed++;
                        continue;
                    }

                    try
                    {
                        if (!win.Enabled)
                        {
                            WindowEditor.Restore(_lmt!.Instance, table);
                            continue;
                        }

                        if (WindowEditor.Apply(_lmt!.Instance, table, win, out string report))
                        {
                            applied++;
                            Log.Info($"[GpTuner] m{win.MotionId}: {report}");
                        }
                        else
                        {
                            failed++;
                        }
                    }
                    catch (Exception e)
                    {
                        failed++;
                        Log.Error($"[GpTuner] apply m{win.MotionId} failed: {e.Message}");
                    }
                }

                RefreshPreview();

                _status = failed > 0
                    ? $"applied {applied}, failed {failed}"
                    : $"applied {applied} window(s)";
            }
            catch (Exception e)
            {
                Log.Error($"[GpTuner] ApplyAll failed: {e.Message}");
            }
        }

        private void RestoreAll(bool saveConfig)
        {
            if (LmtAlive(_lmt))
            {
                foreach (var table in _config.Tables)
                {
                    try
                    {
                        WindowEditor.Restore(_lmt!.Instance, table);
                    }
                    catch (Exception)
                    {
                    }
                }
            }

            if (saveConfig)
            {
                foreach (var win in _config.Windows)
                {
                    win.StartShift = 0f;
                    win.EndShift = 0f;
                }

                ConfigStore.Save(_config);
            }

            RefreshPreview();
            _status = "restored to vanilla";
        }

        private void RefreshPreview()
        {
            _preview.Clear();

            foreach (var win in _config.Windows)
            {
                var table = TableFor(win.MotionId);
                if (table == null)
                    continue;

                _preview[win.MotionId] = WindowEditor.Resolve(table, win);
            }
        }

        // --------------------------------------------------------------------------- ui

        public void OnImGuiRender()
        {
            try
            {
                ImGui.TextColored(new System.Numerics.Vector4(0.4f, 1f, 0.4f, 1f), "GP Tuner (Charge Blade)");
                ImGui.Text($"status: {_status}");

                ImGui.Text("path: " + WeaponCatalog.ByKey(ChargeBladeKey).LmtPath);
                ImGui.Text($"list: {(LmtAlive(_lmt) ? "loaded" : "not loaded")}   windows: {_config.Windows.Count}");

                if (ImGui.Button("Apply"))
                    ApplyAll();
                ImGui.SameLine();
                if (ImGui.Button("Restore"))
                    RestoreAll(saveConfig: true);
                ImGui.SameLine();
                if (ImGui.Button("Reload"))
                {
                    _lmt = null;
                    TryLoadChargeBlade();
                    ApplyAll();
                }
                ImGui.SameLine();
                if (ImGui.Button(_confirmScan ? "Confirm rebuild##confirm" : "Scan windows"))
                {
                    if (_confirmScan)
                    {
                        _confirmScan = false;
                        BuildWindowsFromScan();
                    }
                    else
                    {
                        _confirmScan = true;
                    }
                }

                if (_confirmScan)
                {
                    ImGui.SameLine();
                    if (ImGui.SmallButton("Cancel"))
                        _confirmScan = false;
                    ImGui.SameLine();
                    ImGui.TextColored(new System.Numerics.Vector4(1f, 0.75f, 0.3f, 1f),
                        "rebuild discards all edits");
                }

                ImGui.Separator();

                bool enabled = _config.Enabled;
                if (ImGui.Checkbox("Enabled", ref enabled))
                {
                    _config.Enabled = enabled;
                    ConfigStore.Save(_config);
                    ApplyAll();
                }

                ImGui.Separator();
                ImGui.Text("Guard point windows");

                if (ImGui.SmallButton("Reset names"))
                {
                    foreach (var win in _config.Windows)
                        win.Name = string.IsNullOrEmpty(win.DefaultName)
                            ? $"MOTION_{win.MotionId}"
                            : win.DefaultName;
                    ConfigStore.Save(_config);
                    _status = "names reset";
                }

                ImGui.SameLine();
                ImGui.TextColored(new System.Numerics.Vector4(0.6f, 0.6f, 0.6f, 1f),
                    "(restore the original labels)");

                bool any = false;

                foreach (var win in _config.Windows)
                {
                    any = true;
                    var table = TableFor(win.MotionId);

                    bool en = win.Enabled;
                    if (ImGui.Checkbox($"##en{win.MotionId}", ref en))
                    {
                        win.Enabled = en;
                        ConfigStore.Save(_config);
                        _dirty = true;
                    }

                    ImGui.SameLine();
                    if (ImGui.SmallButton($"play##p{win.MotionId}"))
                        MotionPreview.Request(win.MotionId);

                    ImGui.SameLine();
                    ImGui.SetNextItemWidth(200f);
                    string name = win.Name;
                    if (ImGui.InputText($"##name{win.MotionId}", ref name, 64))
                    {
                        win.Name = name;
                        ConfigStore.Save(_config);
                    }

                    ImGui.SameLine();
                    ImGui.TextColored(new System.Numerics.Vector4(1f, 0.8f, 0.4f, 1f), $"[m{win.MotionId}]");

                    if (table == null || !table.HasWindow)
                    {
                        ImGui.SameLine();
                        ImGui.TextColored(new System.Numerics.Vector4(0.9f, 0.5f, 0.4f, 1f), "no baseline");
                        continue;
                    }

                    ImGui.SameLine();
                    ImGui.TextColored(new System.Numerics.Vector4(0.6f, 1f, 0.6f, 1f),
                        $"vanilla {table.VanillaStart:0}-{table.VanillaEnd:0} / {table.Frames}f");

                    ImGui.Indent(20f);
                    ImGui.PushItemWidth(110f);

                    int span = (int)MathF.Floor(table.VanillaEnd - table.VanillaStart) - 1;
                    if (span < 1) span = 1;

                    int startMin = -span;
                    int startMax = (int)MathF.Floor(table.VanillaStart);
                    if (startMax < 1) startMax = 1;

                    int endMin = -span;
                    int endMax = (int)MathF.Ceiling(table.Frames - table.VanillaEnd);
                    if (endMax < 1) endMax = 1;

                    ImGui.Text("start");
                    ImGui.SameLine();
                    int st = (int)MathF.Round(win.StartShift);
                    if (st < startMin) st = startMin;
                    if (st > startMax) st = startMax;
                    if (ImGui.SliderInt($"##s{win.MotionId}", ref st, startMin, startMax, "%d"))
                        win.StartShift = st;
                    bool startEdited = ImGui.IsItemDeactivatedAfterEdit();
                    ImGui.SameLine();
                    ImGui.Text(st >= 0 ? "earlier" : "later");

                    ImGui.SameLine();
                    ImGui.Text("end");
                    ImGui.SameLine();
                    int en2 = (int)MathF.Round(win.EndShift);
                    if (en2 < endMin) en2 = endMin;
                    if (en2 > endMax) en2 = endMax;
                    if (ImGui.SliderInt($"##e{win.MotionId}", ref en2, endMin, endMax, "%d"))
                        win.EndShift = en2;
                    bool endEdited = ImGui.IsItemDeactivatedAfterEdit();
                    ImGui.SameLine();
                    ImGui.Text(en2 >= 0 ? "later" : "earlier");

                    if (startEdited || endEdited)
                    {
                        ConfigStore.Save(_config);
                        _dirty = true;
                    }

                    if (_preview.TryGetValue(win.MotionId, out var res) && res.Ok)
                    {
                        bool clamped = res.StartClamped || res.EndClamped;
                        var col = clamped
                            ? new System.Numerics.Vector4(1f, 0.75f, 0.35f, 1f)
                            : new System.Numerics.Vector4(0.7f, 0.9f, 1f, 1f);

                        ImGui.TextColored(col,
                            $"   now {res.Start:0.#}-{res.End:0.#}" + (clamped ? " (clamped)" : ""));
                    }

                    ImGui.PopItemWidth();
                    ImGui.Unindent(20f);
                }

                if (!any)
                {
                    ImGui.TextColored(new System.Numerics.Vector4(0.9f, 0.7f, 0.3f, 1f),
                        "no windows yet - press \"Reload\" then \"Scan windows\"");
                }
            }
            catch (Exception e)
            {
                Log.Error($"[GpTuner] OnImGuiRender failed: {e.Message}");
            }
        }
    }
}
