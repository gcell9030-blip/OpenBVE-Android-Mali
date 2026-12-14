#!/usr/bin/env python3
import glob
import os

extra_dlls = glob.glob("src-openbve/packages/**/OpenTK*.dll", recursive=True) + glob.glob("src-openbve/bin_release/*.dll")
csproj_path = "app/OpenBveAndroid.csproj"
csproj_txt = open(csproj_path, encoding="utf-8").read()

refs = []
seen = set()
for dll in extra_dlls:
    abs_dll = os.path.abspath(dll)
    name = os.path.splitext(os.path.basename(dll))[0]
    if name in seen or name in csproj_txt or name.startswith("System.") or name.startswith("Microsoft."):
        continue
    seen.add(name)
    refs.append(f'    <Reference Include="{name}"><HintPath>{abs_dll}</HintPath></Reference>')

if refs:
    csproj_txt = csproj_txt.replace("</Project>", "  <ItemGroup>\n" + "\n".join(refs) + "\n  </ItemGroup>\n</Project>")
    open(csproj_path, "w", encoding="utf-8").write(csproj_txt)
    print(f"Wired {len(refs)} OpenTK/OpenBVE DLL references.")
