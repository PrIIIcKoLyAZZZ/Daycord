# Known limits

- [Emergency recovery](../backup-and-recovery.md#7-emergency-recovery) covers eligible corruption. Unknown migration histories, checksum mismatches, permissions and general filesystem failures require separate diagnosis. See [persistence](persistence.md).
- Daycord stores data locally and has no built-in cloud sync. See the README for [limitations](../../README.md#limitations), [supported platforms](../../README.md#supported-platforms) and [unsigned release installation](../../README.md#installation).

## Continuous integration

- Pull request CI intentionally performs a single
  Release solution build on Ubuntu.
- Its purpose is compilation validation, including
  C# and Avalonia AXAML.
- Native Windows x64 and macOS ARM64 validation
  is performed before releases.
- A successful CI build does not guarantee
  platform-specific runtime compatibility.