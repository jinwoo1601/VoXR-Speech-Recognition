// ============================================================================
// Purpose:  InternalsVisibleTo declarations for test, editor and probe assemblies
// Layer:    Runtime
// Owns:     (assembly-level attributes)
// Depends:  (none)
// ============================================================================
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Jinwoo1601.VoXR.Tests.Runtime")]
[assembly: InternalsVisibleTo("Jinwoo1601.VoXR.Tests.Editor")]
[assembly: InternalsVisibleTo("Jinwoo1601.VoXR.Editor")]
// The r5-tap device probe (Planning~/features/r5-tap/probe), copied into the host for the Quest check.
[assembly: InternalsVisibleTo("Jinwoo1601.VoXR.TapProbe")]
// The R5 recorder scene (Planning~/features/r5-recorder-scene/recorder), copied into the host for a device build.
[assembly: InternalsVisibleTo("Jinwoo1601.VoXR.R5Recorder")]
