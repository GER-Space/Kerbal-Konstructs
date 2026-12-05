using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// CustomPreLaunchChecks.dll, shipped with Kerbal Konstructs at GameData/CustomPreLaunchChecks/ (the path of the old
// separate mod, so a manual install overwrites the old DLL).
// The code moved into KerbalKonstructs.dll (src/Core/PreLaunchChecks/CPLC.cs). This assembly keeps the old name for:
//  - KSP's dependency check: mods with [KSPAssemblyDependency("CustomPreLaunchChecks", 1, 0)] still load
//  - .NET: mods compiled against CustomPreLaunchChecks.dll look for CPLC here and are forwarded to KerbalKonstructs.dll
// Only CPLC was ever used by other mods; AsmUtils was KK's own and is gone (KK uses Harmony now).

[assembly: AssemblyTitle("CustomPreLaunchChecks")]
[assembly: AssemblyDescription("Forwards CustomPreLaunchChecks.CPLC to Kerbal Konstructs")]
[assembly: AssemblyProduct("CustomPreLaunchChecks")]
[assembly: AssemblyCopyright("Copyright © 2019")]
[assembly: ComVisible(false)]

// the same assembly version as the old DLL, which mods were compiled against
[assembly: AssemblyVersion("1.12.5.0")]
[assembly: AssemblyFileVersion("2.0.0.0")]

[assembly: KSPAssembly("CustomPreLaunchChecks", 2, 0)]
[assembly: KSPAssemblyDependency("KerbalKonstructs", 1, 12)]

[assembly: TypeForwardedTo(typeof(CustomPreLaunchChecks.CPLC))]
