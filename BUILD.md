# Build Guide / 编译指南

This mod targets both **RimWorld 1.6** (`net472`) and **RimWorld 1.7** (`net10.0`).
Build the three assemblies in dependency order:

1. `NinjutsuSystem`
2. `SharinganCybernetics`
3. `NinjaSpecialHeroes`

## RimWorld 1.7

```powershell
$rw17 = "C:/Program Files (x86)/Steam/steamapps/common/RimWorld"
$harmony17 = "C:/Program Files (x86)/Steam/steamapps/workshop/content/294100/2009463077/1.7/Assemblies/0Harmony.dll"

dotnet build Source/NinjutsuSystem/NinjutsuSystem.1.7.csproj -c Release -p:RimWorldDir="$rw17" -p:HarmonyAssembly="$harmony17"
dotnet build Source/SharinganCybernetics/SharinganCybernetics.1.7.csproj -c Release -p:RimWorldDir="$rw17" -p:HarmonyAssembly="$harmony17"
dotnet build Source/SpecialHeroes/NinjaSpecialHeroes.1.7.csproj -c Release -p:RimWorldDir="$rw17" -p:HarmonyAssembly="$harmony17"
```

## RimWorld 1.6

```powershell
$rw16 = "C:/path/to/RimWorld-1.6"
$harmony16 = "C:/Program Files (x86)/Steam/steamapps/workshop/content/294100/2009463077/1.6/Assemblies/0Harmony.dll"

dotnet build Source/NinjutsuSystem/NinjutsuSystem.csproj -c Release -p:RimWorldDir="$rw16" -p:HarmonyAssembly="$harmony16"
dotnet build Source/SharinganCybernetics/SharinganCybernetics.csproj -c Release -p:RimWorldDir="$rw16" -p:HarmonyAssembly="$harmony16"
dotnet build Source/SpecialHeroes/NinjaSpecialHeroes.csproj -c Release -p:RimWorldDir="$rw16" -p:HarmonyAssembly="$harmony16"
```

## Notes

- Output DLLs are written directly to `1.6/Assemblies/` and `1.7/Assemblies/`.
- `1.7/Assets.zip*` is excluded from Git due to GitHub's 100 MB file limit; RimWorld loads unpacked textures and sounds from `1.7/Textures` and `1.7/Sounds` automatically.
- Code and XML definitions are licensed under the [MIT License](LICENSE).
