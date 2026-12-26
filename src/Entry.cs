// Copyright (C) 2026 TimeLight contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using HarmonyLib;
using Meitou.Game.Rendering.Post;
using Meitou.Game.Rendering.Upscalers;
using Meitou.Modding;

namespace TimeLightDlssPresets;

public sealed class Options
{
    [Setting("DLSS preset", Options = new[] { "Game", "E", "F" },
        Hint = "Requires DLSS in Graphics. Game passes through the current preset. E and F can reduce GPU time at the cost of fine detail.")]
    public string Preset { get; set; } = "Game";
}

public sealed class Entry : IMod
{
    const string Usage = "tldlss [status|game|e|f|saved]";
    static volatile int selected;
    static volatile string last = "waiting for DLSS";
    static volatile bool hookActive;
    static volatile string hookError;
    static readonly bool pinned = uint.TryParse(Environment.GetEnvironmentVariable("MEITOU_DLSS_PRESET"), out _);
    readonly Options options = new();

    public void Initialize(ModContext context)
    {
        if (context == null) return;
        try
        {
            var group = context.AddSettings(options);
            group.Changed += _ => Restore();
            Restore();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("[TimeLightDlssPresets] warning: settings init failed: " + ex.Message);
        }
        try
        {
            context.AddConsoleCommand("tldlss", Usage, "Try a preset for this session. Use Settings > Mods to save it.",
                ctx => Command(ctx.Arguments));
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("[TimeLightDlssPresets] warning: console command registration failed: " + ex.Message);
        }
        try
        {
            hookActive = Install(context.Harmony);
        }
        catch (Exception ex)
        {
            hookActive = false;
            hookError = ex.GetType().Name + ": " + ex.Message;
            Console.Error.WriteLine("[TimeLightDlssPresets] warning: DLSS preset hook disabled: " + hookError);
        }
    }

    internal static bool Install(Harmony harmony)
    {
        if (harmony == null)
        {
            hookError = "Harmony instance is null";
            Console.Error.WriteLine("[TimeLightDlssPresets] warning: " + hookError + ", skipping PostProcess.UpscaleInputsFor hook.");
            return false;
        }
        // Same input boundary as VR-Perf. The manifest excludes simultaneous use.
        var target = AccessTools.DeclaredMethod(typeof(PostProcess), "UpscaleInputsFor");
        if (target == null)
        {
            hookError = "PostProcess.UpscaleInputsFor not found";
            Console.Error.WriteLine("[TimeLightDlssPresets] warning: " + hookError + ", skipping DLSS preset hook.");
            return false;
        }
        if (target.ReturnType != typeof(UpscaleInputs))
        {
            hookError = "PostProcess.UpscaleInputsFor return type changed to " + target.ReturnType.FullName;
            Console.Error.WriteLine("[TimeLightDlssPresets] warning: " + hookError + ", skipping DLSS preset hook.");
            return false;
        }
        harmony.Patch(target, postfix: new HarmonyMethod(typeof(Entry), nameof(AdjustInputs)));
        hookError = null;
        return true;
    }

    static int Parse(string value) => value?.Trim().ToUpperInvariant() switch
    {
        "GAME" => 0, "E" => 5, "F" => 6, _ => -1
    };

    void Restore() => selected = Math.Max(0, Parse(options.Preset));

    internal string Command(IReadOnlyList<string> args)
    {
        if (args.Count > 1) return Usage;
        string value = args.Count == 0 ? "status" : args[0].ToLowerInvariant();
        if (value == "saved") Restore();
        else if (value != "status")
        {
            int next = Parse(value);
            if (next < 0) return Usage;
            selected = next;
        }
        string active = selected switch { 5 => "E", 6 => "F", _ => "Game" };
        string hookNote = hookActive ? "" : $" (hook disabled: {hookError ?? "unknown"})";
        return $"tldlss selected={active} saved={options.Preset} last={last}" +
            (pinned ? " (MEITOU_DLSS_PRESET takes priority)" : "") + hookNote;
    }

    sealed record Sample(string Backend, uint Preset, int Width, int Height, int OutputWidth, int OutputHeight);
    static Sample previous;

    static void AdjustInputs(PostProcess __instance, ref UpscaleInputs __result)
    {
        var external = __instance?.External;
        if (__result == null || external is not (NgxDlssUpscaler or DlssUpscaler)) return;
        uint code = (uint)selected;
        if (!pinned && code != 0 && __result.Preset != code)
            __result = __result with { Preset = code };

        // Format once per change. An input hint cannot confirm the driver model.
        string backend = external is NgxDlssUpscaler ? "NGX" : "Streamline";
        var p = previous;
        if (p != null && p.Backend == backend && p.Preset == __result.Preset &&
            p.Width == __result.RenderWidth && p.Height == __result.RenderHeight &&
            p.OutputWidth == __result.DisplayWidth && p.OutputHeight == __result.DisplayHeight) return;
        var s = new Sample(backend, __result.Preset, __result.RenderWidth, __result.RenderHeight, __result.DisplayWidth, __result.DisplayHeight);
        previous = s;
        last = $"{backend} input={s.Preset} {s.Width}x{s.Height} to {s.OutputWidth}x{s.OutputHeight}";
    }
}
