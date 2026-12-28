# BlimpShade

BlimpShade is Blimpstrap's renamed and patched copy of [Luminex Shaders](https://github.com/10reasonsto10/Luminex-Shaders)
(MIT, see `LICENSE`). It loads ReShade inside Roblox and gives ReShade Roblox's real depth buffer.

## What changed from Luminex

- **Real depth capture.** Luminex installed its `OMSetRenderTargets` hooks on a dummy D3D11 device.
  Roblox calls its own context's entry points, so the hook never saw the scene depth. BlimpShade hooks
  the real immediate `ID3D11Device`/`ID3D11DeviceContext` when the swap chain is first presented, plus
  a deferred context from the same device. It also checks the depth view already bound at that moment.
- **Scene depth selection.** Keeps a small table of bound depth views, prefers the one matching the
  back buffer and the most used view, and picks the right one even when early frames only have a
  shadow or post-process target.
- **No wasted work.** When the full ReShade runtime initializes, the built-in fallback shaders and
  textures are not compiled/allocated. A depth shader resource view is cached instead of being created
  every frame. No depth copy is made when the game's depth texture can be sampled directly.
- **Renamed** to BlimpShade files/config/logs: `BlimpShadeLoader.exe`, `BlimpShadeRuntime.dll`,
  `BlimpShadeReShadeRuntime.dll`, `Config/BlimpShade.ini`, `Logs/BlimpShade.log`.

`BlimpShadeReShadeRuntime.dll` is ReShade 6.8.0 built with the embedded-runtime patch from Luminex
(BSD 3-Clause; see `src/Mimistrap/Assets/BlimpShade/ReShade-LICENSE.txt`). The ReShade exports keep
their Luminex names because that binary is loaded by name.

## Building

The prebuilt files in `src/Mimistrap/Assets/BlimpShade` were built on Windows x64 with
[w64devkit](https://github.com/skeeto/w64devkit) (GCC 16, no Visual Studio needed), MinHook v1.3.4,
Dear ImGui v1.92.3 and ReShade 6.8.0's `reshadefx` compiler sources (commit
`358c345ca2fe64f86e67c694f8379c356627adcb`).

`src/loader.cpp` is built as `BlimpShadeLoader.exe`; `src/runtime.cpp`, `runtime_entry.cpp`,
MinHook's C files, ImGui's DX11/Win32 files and ReShade's `effect_*.cpp` files are linked into
`BlimpShadeRuntime.dll` with `-ld3d11 -ldxgi -ld3dcompiler -luser32 -lgdi32 -lshlwapi -lole32 -ldwmapi`.
`effect_preprocessor.cpp` needs `-include share.h` under MinGW. The DLL and exe are stripped.
