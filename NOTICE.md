# Plumbob Engine notices

Plumbob Engine
Copyright (C) 2026 testinglol and contributors
https://github.com/testinglol/plumbob-engine

Plumbob Engine is free software: you can redistribute it and/or modify it under the terms of the GNU General Public License, version 3, as published by the Free Software Foundation, together with the additional terms below. It is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. The full license is in the `LICENSE` file.

## Additional terms

These terms supplement the GNU General Public License under its section 7.

1. **Credit (section 7(b)).** Copies and modified versions must keep this notice, including the project name, the copyright line and the link to https://github.com/testinglol/plumbob-engine. If a modified version displays legal notices or credits in its interface, they must include the same three items.
2. **Origin (section 7(c)).** You may not misrepresent the origin of Plumbob Engine. Modified versions must be clearly marked as changed and as based on Plumbob Engine.
3. **Names (sections 7(d) and 7(e)).** The license does not let you use the names of the authors for publicity, and grants no rights under trademark law to the Plumbob Engine name or logo. You may use the name to say truthfully that your work is based on Plumbob Engine.

## Permission for packs

As an additional permission under section 7, you may combine Plumbob Engine with add-on packs that interact with it only through the interfaces in `native/SimsPluginApi`, and distribute those packs under terms of your choice. This permission does not cover packs that contain code from Plumbob Engine outside `native/SimsPluginApi` and `native/Examples`.

## Parts under the MIT License

- The plugin SDK in `native/SimsPluginApi` (distributed as `SimsPluginApi.dll`) and the example packs in `native/Examples`.
- Plumbob Engine 0.9.23 and earlier were released under the MIT License. Code from those versions remains available under it, and its notice is kept here:

```
Copyright (c) 2026 testinglol

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Material outside this license

The license covers only the work of the Plumbob Engine authors. It grants no rights to *The Sims*, its artwork, characters, sounds or trademarks, which belong to Electronic Arts Inc. and its licensors. This includes any original game artwork reflected in the map extensions in `native/SimsSDL/ExtendedMaps`, the application icon and screenshots.

## Acknowledgments

The rules for visiting neighbors follow the `visit_lots` mod of [SimsModLoader](https://github.com/SimReMods/SimsModLoader).

## Third-party software

| Component | License | Copyright |
| --- | --- | --- |
| [SDL](https://github.com/libsdl-org/SDL) | zlib | Copyright (C) 1997-2026 Sam Lantinga |
| [.NET runtime](https://github.com/dotnet/runtime) | MIT | Copyright (c) .NET Foundation and Contributors |
| [NLayer](https://github.com/naudio/NLayer) | MIT | Copyright (c) 2018 Mark Heath, Andrew Ward & Contributors |
| [StbImageSharp](https://github.com/StbSharp/StbImageSharp) | Public domain or MIT | StbImageSharpTeam |
| [StbImageWriteSharp](https://github.com/StbSharp/StbImageWriteSharp) | Public domain | StbImageWriteSharpTeam |

The .NET runtime includes components listed in its own [third-party notices](https://github.com/dotnet/runtime/blob/main/THIRD-PARTY-NOTICES.TXT).

The Windows build of SDL is modified with `native/SDL3/d3d12-descriptor-heaps.patch`.

### MIT License

The MIT text above applies to the MIT components in this table, under their own copyright lines.

### zlib License

```
This software is provided 'as-is', without any express or implied
warranty.  In no event will the authors be held liable for any damages
arising from the use of this software.

Permission is granted to anyone to use this software for any purpose,
including commercial applications, and to alter it and redistribute it
freely, subject to the following restrictions:

1. The origin of this software must not be misrepresented; you must not
   claim that you wrote the original software. If you use this software
   in a product, an acknowledgment in the product documentation would be
   appreciated but is not required.
2. Altered source versions must be plainly marked as such, and must not be
   misrepresented as being the original software.
3. This notice may not be removed or altered from any source distribution.
```
