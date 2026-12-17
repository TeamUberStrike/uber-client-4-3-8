# SDK empty-response fix (#218)

The client ships the SDK as a DLL without its source. This tool reproduces the
checked-in binary fix: `SoapClient.MakeRequest` records an absent response body
as zero bytes (`request.bytes?.Length ?? 0`). Statistics remain enabled.

It accepts only the original SDK from main at `2f93e6f8`, checked by SHA-256.
Assembly name/version and public APIs are preserved. Apply the same null check
to the SDK source when that build is available.

With .NET 8 or newer, extract the original DLL and write the patched copy to a
different path:

```sh
git show 2f93e6f8:UberStrike.Unity/Assets/Plugins/UberStrike.UnitySdk.dll > /tmp/UberStrike.UnitySdk.original.dll
dotnet run --project Tools/PatchSdkEmptyResponse -- /tmp/UberStrike.UnitySdk.original.dll /tmp/UberStrike.UnitySdk.patched.dll /Applications/Unity/Unity.app/Contents
```

The last argument is the Unity editor data directory (`Unity.app/Contents` on
macOS, `Editor/Data` on Windows). With only a newer .NET runtime installed, set
`DOTNET_ROLL_FORWARD=Major` for the command.

Validation in Unity 2022.3.62f3 with statistics enabled: the live tutorial's empty
202 response invokes success; local HTTP 200/nonempty and 202/empty invoke
success, and HTTP 500/empty invokes the error callback and increments failures.
