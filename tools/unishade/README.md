# Unishade with ReShade's own menu

`src/Mimistrap/Assets/Shaders/Unishade.exe` is [Unishade](https://github.com/OMouta/Unishade) v0.6.4 (MIT) plus `reshade-menu.patch`.
With `ReShadeMenu=1` under `[Menu]` in `RobloxShadeHost.ini`, the menu key opens ReShade's own menu, and closing it returns to the game.
`Quiet=1` keeps Unishade out of the notification area. Depth is only estimated while an effect that uses it is on.
The overlay covers only the part of the window the game draws in, and capture starts again when the window is maximized or restored: Windows keeps the picture at its old place otherwise.
It goes under the taskbar when that is above the game.
The depth model is slower than the game, so its result always belongs to an older picture. Small copies of both pictures are compared to find how everything moved since, and the depth moves along (`src/depth/depth.cpp`).

Three effects next to it are our own. `BlimpFloor.fx`: floor reflections and corner shadows that stay clean with guessed depth. `BlimpLook.fx`: glow, contrast, colour and sharpness in one light pass. `BlimpBlur.fx`: soft background.

Build it again (MSVC, Windows SDK, CMake and Ninja):
```
git clone --branch v0.6.4 https://github.com/OMouta/Unishade
git -C Unishade apply ../reshade-menu.patch
cmake -S Unishade -B build -G Ninja -DCMAKE_BUILD_TYPE=Release -DBUILD_TESTING=OFF
cmake --build build --target Unishade
```
The launcher installs exactly v0.6.4, so change `Shaders.Release` together with this file, and raise `Shaders.Build` whenever the program or a preset changes.
