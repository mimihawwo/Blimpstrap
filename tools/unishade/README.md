# Unishade with ReShade's own menu

`src/Mimistrap/Assets/Shaders/Unishade.exe` is [Unishade](https://github.com/OMouta/Unishade) v0.6.4 (MIT) plus `reshade-menu.patch`.
With `ReShadeMenu=1` under `[Menu]` in `RobloxShadeHost.ini`, the menu key opens ReShade's own menu, and closing it returns to the game.

`BlimpFloor.fx` next to it is our own effect: floor reflections that stay clean with guessed depth.

Build it again (MSVC, Windows SDK, CMake and Ninja):
```
git clone --branch v0.6.4 https://github.com/OMouta/Unishade
git -C Unishade apply ../reshade-menu.patch
cmake -S Unishade -B build -G Ninja -DCMAKE_BUILD_TYPE=Release -DBUILD_TESTING=OFF
cmake --build build --target Unishade
```
The launcher installs exactly v0.6.4, so change `Shaders.Release` together with this file.
