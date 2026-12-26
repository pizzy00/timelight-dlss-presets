TimeLight DLSS Presets [MeitouClient Only] v0.1.4
MeitouClient Only (Requires MeitouClient >=0.29.0, verified on official stable 0.52.0; open-ended gameVersion to survive future updates)
Beta / Work in Progress

Choose E or F for native DLSS to trade some fine detail for GPU headroom.
Game is the default. It leaves the game's own preset untouched. You need
a DLSS-capable NVIDIA GPU and working DLSS in MeitouClient. Stock Kenshi
and RE_Kenshi cannot load this mod.

Installation
1. Extract the install ZIP into Kenshi/mods. You should have
   mods/TimeLightDlssPresets/TimeLightDlssPresets.mod and meitou.json.
2. In the launcher enable TimeLightDlssPresets and start MeitouClient.
   Use only one of this mod and TimeLight VR-Perf. VR-Perf users already
   have this feature through "vrperf dlss-preset f".
3. Select DLSS under Graphics. For a first test at 1080p, set Render
   scale (upscaler) to 0.67. The mod never changes this slider.
4. In Settings > Mods > TimeLightDlssPresets, choose F under DLSS preset.
   Try E if you prefer its image. Choose Game to remove the override.
   To uninstall, disable the mod and remove its folder after quitting.
   Restore your previous graphics settings separately.

Quick comparison
Use the same camera and scene. Keep scale and lighting fixed. Compare
motion, fine grass, distant fences and hair. Give DLSS time to settle
after each change. Use the console for temporary changes.

  tldlss game     pass through the current game setting
  tldlss f        request F (6)
  tldlss e        request E (5)
  tldlss saved    return to the saved menu choice
  tldlss status   report the selection and last DLSS input and size

The status shows the last DLSS request, even after switching AA modes.
Only the menu saves a selection. A numeric MEITOU_DLSS_PRESET environment
variable takes priority. Remove it before launch to let the menu control
the request. The driver decides which model to use. If DLSS is unavailable
or FSR takes over, this mod leaves that path alone.

What the numbers mean
In an earlier frozen valley test on Linux with a 2080 Ti at 1920x1080,
DLSS at 67% took 8.96 ms with the default preset, 7.78 ms with E and
7.70 ms with F. Each value is the median of three 60-frame windows.
TimeLight VR-Perf 0.6.18 supplied the preset override for this test.
Balanced VRS and CAS 0.35 stayed on. Those features are outside this
package. The 14.1% reduction with F was GPU time in one paused scene.
Live FPS may be unchanged, and grass and armor can look softer.

This native preset override follows the idea of OptiScaler's render
preset setting. No OptiScaler runtime, DLSS binaries, frame generation,
simulation changes, VRS or sharpening are bundled.
https://github.com/optiscaler/OptiScaler/blob/master/OptiScaler.ini

Active beta. Visual artifacts or compatibility issues are possible.
AI-assisted coding and tooling. GPL-3.0-or-later. See LICENSE and the
matching source archive. Copyright (C) 2026 TimeLight contributors.
report bugs on the MeitouClient Modding Discord with your GPU, driver,
OS, game version, render scale and tldlss status.
https://discord.gg/uz6HxCxSWx
