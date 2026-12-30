# 002-feat-app-scaffold

- **Repo:** pkhex-native
- **Type:** feat
- **Created:** 2026-12-29
- **Status:** implementing
<!-- Status: specifying, awaiting approval, implementing, done -->

## Context
`pkhex-native/` is an empty directory and not yet a git repository. The user wants PKHeX.Core as the core, Compose Multiplatform for the UI, Swift only where something is Swift-specific, targets Desktop + Android + iOS, and mise managing the toolchain.

Machine: Apple silicon, mise 2026.12.20 installed and activated. Only the Swift command line tools are present; full Xcode is not installed, and the user does not want to install it (2026-12-29). The user accepts a hosted macOS CI runner for iOS, started by hand with a choice of platform. GitHub's `macos-26` arm64 runner has Xcode 26.6 and the iOS 26.5 SDK.

Findings from a throwaway experiment (PKHeX.Core 26.12.2, .NET SDK 10.0.405 from mise):

| Question | Result |
|---|---|
| Does PKHeX.Core compile with NativeAOT? | Yes for osx-arm64: a 23 MB dylib, called successfully from outside .NET. |
| Does it behave the same as normal .NET? | Output was identical for blank saves of 18 game versions (create, set a slot, write, reopen, legality check). |
| AOT warnings | Trim warnings, plus `PrintMembers` on three Gen 3 save block records always throws. Only their `ToString()` is affected. |
| Usable test data without real saves | Blank Black/White, Black 2/White 2 and Brilliant Diamond saves reopen correctly. Blank saves of the other versions tried do not, in normal .NET either. |
| Android | Restore and C# compile pass for `linux-bionic-arm64` and `android-arm64`; native output is untested because it needs the NDK. Microsoft labels NativeAOT on Android experimental. |
| iOS | Restore passes with `PublishAotUsingRuntimePack=true`; native output is untested because it needs the iOS SDK from full Xcode. |

## Spec
- FR-001: On a Mac with mise, `mise install` followed by documented `mise run` tasks builds and runs the project. No tool is installed by hand, and the Xcode app is not needed locally; the Swift command line tools are enough for desktop and Android.
- FR-002: PKHeX.Core is an unmodified, version-pinned dependency. All game logic (save parsing, names, legality) comes from it, and none is reimplemented in Kotlin or Swift.
- FR-003: The user can pick a save file and see its game, generation, trainer name and box count, and browse each box with species, nickname, level, shiny state and legality.
- FR-004: An unrecognised, empty or corrupt file shows an error message and the app stays usable.
- FR-005: The same Compose UI runs as a desktop app, an Android app and an iOS app. Swift is limited to the iOS host. Every platform can be built locally or in CI with the same command, given the host it needs: iOS needs a Mac with full Xcode, and desktop builds for the OS it runs on.
- FR-006: Opening a save never modifies the file on disk.
- FR-007: The repository carries GPL-3.0-or-later licensing, which PKHeX.Core requires of a distributed app.
- FR-008: A GitHub Actions workflow builds the platforms the user ticks (macOS, Windows, Linux, Android, iOS) and attaches each result as a download. It starts only when the user runs it by hand, never on push, pull request or schedule.

Out of scope:
- Running the iOS app on a physical iPhone, which needs Apple code signing. CI produces a simulator app and an unsigned device build.
- Editing Pokémon or trainers and saving changes (the natural next item).
- Sprites and other game artwork.
- Signing, store distribution and installers. Windows and Linux are built in CI but not tested by hand.
- Creating the GitHub repository and pushing to it, unless the user asks.
- Android on x86 or 32-bit devices.

## Plan
**Approach.** A small C# library wraps PKHeX.Core and is compiled with NativeAOT behind one C interface. Desktop and Android call it through JNA from shared Kotlin code, with no hand-written JNI. iOS links the same interface statically through Kotlin/Native cinterop. The alternative, a background .NET process, was rejected because iOS does not allow it.

**C interface** (`core/include/pkhex_bridge.h`): `pkx_open(bytes, len)`, `pkx_box(handle, index)`, `pkx_close(handle)`, `pkx_free(ptr)`. Results are UTF-8 JSON, either a value or an error. No exception crosses the boundary. The library receives bytes and never a path (FR-006).

**Files**
- `mise.toml` (FR-001): pins .NET 10.0.405, Temurin JDK 21, Gradle 9.8.1 and the Android SDK command line tools, plus the tasks `setup-android`, `test`, `desktop` (run), `build-desktop`, `build-android` and `build-ios`.
- `core/PkhexBridge/` and `core/PkhexBridge.Tests/` (FR-002, FR-003, FR-004): bridge and xUnit tests. PKHeX.Core 26.12.2 from NuGet.
- `shared/` (FR-003, FR-004, FR-005): Kotlin Multiplatform library. `commonMain` has models, state and all Compose UI; a source set shared by desktop and Android has the JNA binding. `iosMain` has the cinterop binding. The iOS targets are enabled only by a Gradle property that the iOS task sets, so other builds never look for Xcode.
- `iosApp/` (FR-005): SwiftUI host and an XcodeGen `project.yml`; XcodeGen is installed by mise when the iOS task runs.
- `.github/workflows/build.yml` (FR-008): `workflow_dispatch` only, one checkbox per platform and one job per ticked platform. Every job installs its tools from the same `mise.toml` and runs the same mise task as a local build.
- `desktopApp/`, `androidApp/` (FR-005): thin entry points. Android is its own module because AGP 9 needs that.
- `settings.gradle.kts`, `build.gradle.kts`, `gradle/libs.versions.toml`, Gradle wrapper, `.gitignore`, `LICENSE`, `README.md` (FR-001, FR-007).

**Versions.** Kotlin 2.5.0, Compose Multiplatform 1.13.0, Android Gradle Plugin 9.4.1, Gradle 9.8.1. Newer Gradle and AGP releases exist but fall outside Kotlin 2.5.0's documented support range. Other dependencies: JNA, kotlinx-serialization, kotlinx-coroutines, FileKit (file picker; also supports iOS).

**Identifiers.** App name "PKHeX Native", package and application ID `app.pkhexnative`.

**Risks**
- NativeAOT on Android is experimental. T005 tests it before any Android UI work. If it fails, stop and revise the plan.
- Kotlin 2.5.0 is documented against Xcode 27.0, but the runner has 26.6. If the iOS job fails for that reason, move to Kotlin 2.4.21 (documented against Xcode 26.4) as a plan revision.
- The workflow and the iOS app cannot be verified until the repository is on GitHub and the user runs the workflow. FR-008 and the iOS part of FR-005 stay open until then. macOS runner minutes are billed at a higher rate on private repositories.

**Machine changes.** mise downloads the pinned tools into its own directory. `sdkmanager` adds the Android platform, build tools, NDK, emulator and one arm64 system image (several GB), which requires accepting Google's Android SDK licences. The user runs `mise run setup-android` and accepts them personally.

**Constitution check.** The shared constitution described another project, so its stack and test commands do not apply here. This item adds a section for pkhex-native. Its general rules are followed: tests first, and dependencies listed above for approval.

## Approval
- [x] Go-ahead from the user on 2026-12-29, given as "everything can be build locally or via action". Read as approval plus the requirement that every platform builds both ways (FR-005, FR-008 updated). The Android licence question was not answered, so that step is left to the user.

## Tasks
- [x] T001 (FR-001, FR-007) Run `git init`; add `mise.toml`, `.gitignore`, `LICENSE` and the constitution section; install the tools.
- [x] T002 (FR-002, FR-003, FR-004, FR-006) Write failing bridge tests using generated Gen 5 and Gen 8 saves plus empty and corrupt input.
- [x] T003 (FR-002, FR-003, FR-004) Implement the bridge and header until the tests pass; build the macOS library.
- [x] T004 (FR-003, FR-004, FR-005) Add the Gradle build, shared models, JNA binding (tests first, against the real library) and Compose UI; run the desktop app with a generated save.
- [x] T005 (FR-005) After the user runs `setup-android`: build the bridge for Android arm64 and prove it loads on an emulator.
- [x] T006 (FR-005) Add `androidApp`; open a generated save on the emulator.
- [x] T007 (FR-005) Add the iOS binding and `iosApp`.
- [x] T008 (FR-008) Add the manual build workflow and check its syntax with actionlint; the user runs it after pushing.
- [ ] T009 (—) Write the README, run all tests and builds, and record evidence.

## Verification
| Requirement | Evidence | Pass |
|---|---|---|
| FR-001 | `mise install`, then `mise run test` and `mise run build-desktop` from a clean tree. `mise run build-android` and `mise run test-android` also pass after `setup-android` and `setup-emulator`. | [x] |
| FR-002 | PKHeX.Core 26.12.2 from NuGet, unmodified; `core/PkhexBridge/Bridge.cs` is the only caller. | [x] |
| FR-003 | `BridgeTests`, `RealLibraryTest` and `AppContentTest.opensASaveAndBrowsesBoxes` (UI test on the compiled library). The system file dialog itself was not exercised. | [x] |
| FR-004 | `BridgeTests` (empty, random and truncated data), `AppContentTest.showsAnErrorAndKeepsWorking`, `refusesHugeFilesWithoutReadingThem`. | [x] |
| FR-005 | macOS: tests pass and the packaged app starts. Android: `OnDeviceTest` passes on an API 37 emulator, and a Brilliant Diamond sample was opened through the system file picker. iOS: written, not compiled (needs the workflow or Xcode). | [ ] |
| FR-006 | The bridge receives bytes, never a path; `Opening_and_browsing_leaves_the_input_untouched`. | [x] |
| FR-007 | `LICENSE` (GPL v3 text) and README. | [x] |
| FR-008 | `.github/workflows/build.yml` passes actionlint; not run yet. | [ ] |

## Notes
The feasibility experiment lived in a temporary directory and is not part of the repository. It left .NET SDK 10.0.405 installed in mise and packages in the NuGet cache.

Details that differ from the plan (minor, same approach):
- iOS links the bridge as an embedded dynamic framework instead of a static library. A NativeAOT static library would also need the .NET runtime libraries linked by hand.
- Android uses the `android-arm64` runtime and exports `JNI_OnLoad`, because .NET cryptography there needs the Java VM. Some saves, such as Brilliant Diamond, need cryptography. `OnDeviceTest` covers this.
- iOS and Android code was written before Android was proven on an emulator, because that waits for the user to accept the SDK licence.
- Added: `core/SampleSaves` (generated test saves), an on-device Android test, and a 128 MB file size limit.

- Android compiles against platform 37.1, not 37.0, because Compose 1.13 requires it. `setup-android` now installs 37.1.
- The app bundles the Java half of .NET's Android cryptography from the runtime pack. Without it the library aborts on load.

Waiting on the user: pushing to GitHub and running the workflow (iOS part of FR-005, FR-008).
