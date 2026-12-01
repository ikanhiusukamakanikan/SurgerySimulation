# XR startup warning fixes

The project uses Unity OpenXR 1.16.1 and Meta XR Core 207.0.0.

- Removed the disabled, unreferenced `MockInteractionFeature Standalone` and
  `MockInteractionFeature Android` subassets from `Assets/XR/Settings/OpenXRPackageSettings.asset`.
  They referenced the unavailable `Unity.XR.OpenXR.Tests` assembly. All other
  settings and feature references are preserved.
- `Assets/Editor/MetaXrOptionalExtensionPatch.cs` guards the SDK's
  `xrAgenticRegisterExternalToolMETAX1` lookup with its existing
  `_agenticExternalToolEnabled` flag. Supported runtimes still bind the command;
  runtimes without the optional extension skip the lookup.

The Editor reapplies this narrow source patch after a package-cache restore and
requests recompilation. It only modifies the registry cache inside this project's
`Library/PackageCache`, only for Core 207.0.0, and preserves file attributes and
line endings. Repeated reloads do not rewrite an already patched file. It does
not modify embedded/local SDK packages or other SDK versions.

After upgrading Meta XR Core, check whether upstream guards the lookup and remove
the Editor workaround when it is no longer needed. Other runtime-extension
warnings are outside this patch's scope.

## Validation on 2026-11-17

- The patched Meta assembly and the full project Editor assembly compile with
  Unity 6000.4.6f1. Android player scripts also compile in an isolated project copy.
- All 62 remaining OpenXR subassets load. The isolated run emitted no missing-script warnings.
- Existing checks passed: 448 surgery geometry assertions, 234 DCL scoring
  assertions, and 18 packing/Pringle assertions (700 total).
- The original scene, gameplay scripts, package manifests, and other existing
  project settings remain unchanged. Every retained XR settings block is byte-identical.
- Live XR initialization could not complete: Oculus returned
  `XR_ERROR_FORM_FACTOR_UNAVAILABLE` from `xrGetSystem`. Display/input operation,
  the DCL menu assertion, and physical headset/controller interactions remain unverified.

See `XrStartupWarnings-results.txt` for the recorded results. The isolated run
reused the project's exact cached packages through local paths without changing
the working project's package manifest.
