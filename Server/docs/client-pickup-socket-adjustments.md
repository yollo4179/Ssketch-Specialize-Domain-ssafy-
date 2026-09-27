# PICKUP socket adjustments — 2026-09-27

Requested transforms apply to the held PICKUP root relative to its socket, shared across characters. Model child transforms changed earlier in this session were restored to their original values. Character bone axes and animations can still affect the visible pose.

| Item | Root local position | Root local Euler rotation |
| --- | --- | --- |
| Baseball bat | (0, 0, 0.11) | (180.43, 0.16, 17.23) |
| Smoke grenade | (-0.019, 0, 0.082) | (0, 0, 0) |
| Flashbang | (-0.019, 0, -0.047) | (0, 0, 0) |
| Stun gun | (0, 0, -0.011) | (0, 0, 0) |
| Electric shocker | (-0.01, -0.171, 0.047) | (0, 0, 0) |
| Rocket launcher | (-0.072, -0.028, -0.238) | (0, 0, 0) |
| Grenade | (0, 0, -0.103) | (0, 0, 0) |

GunPoint uses local position (0, 0.15, 0) and Euler rotation (-90, 0, 153.7), without the additional character grip correction.

WeaponDefinition and WeaponCatalog hold the root pose settings. CatalogWeapon applies them during pickup and while held; HostAuthorityObjectReplica uses the same settings for replicated attachments. Grenade has no model assigned in the current catalog.

Validation: dotnet build Assembly-CSharp.csproj succeeded with 0 errors and 5 warnings in other files; git diff --check passed. Unity Play Mode and visual checks across characters were not performed.
