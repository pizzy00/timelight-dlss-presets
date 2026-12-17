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
    static readonly bool pinned = uint.TryParse(Environment.GetEnvironmentVariable("MEITOU_DLSS_PRESET"), out _);
    readonly Options options = new();

    public void Initialize(ModContext context)
    {
        var group = context.AddSettings(options);
        group.Changed += _ => Restore();
        Restore();
        context.AddConsoleCommand("tldlss", Usage, "Try a preset for this session. Use Settings > Mods to save it.",
            ctx => Command(ctx.Arguments));
        Install(context.Harmony);
    }

    internal static void Install(Harmony harmony)
    {
        // Same input boundary as VR-Perf. The manifest excludes simultaneous use.
        var target = AccessTools.DeclaredMethod(typeof(PostProcess), "UpscaleInputsFor")
            ?? throw new MissingMethodException("PostProcess.UpscaleInputsFor");
        harmony.Patch(target, postfix: new HarmonyMethod(typeof(Entry), nameof(AdjustInputs)));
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
        return $"tldlss selected={active} saved={options.Preset} last={last}" +
            (pinned ? " (MEITOU_DLSS_PRESET takes priority)" : "");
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
