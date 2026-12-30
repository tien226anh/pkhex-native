// Runs the .NET builds, so every platform is built the same way locally and in CI.
// `dotnet` must be on the PATH; `mise run` and an activated mise shell take care of that.

plugins { base }

val coreSources = fileTree(projectDir) {
    include("PkhexBridge/**", "SampleSaves/**", "PkhexBridge.Tests/**", "Directory.Build.props")
    exclude("**/bin/**", "**/obj/**")
}

/** Publishes the bridge for one .NET runtime identifier and copies the library to [target]. */
fun registerBridge(name: String, rid: String, built: String, target: String, vararg options: String) =
    tasks.register<Exec>(name) {
        group = "core"
        description = "Builds the native PKHeX.Core bridge for $rid."
        val publishDir = layout.buildDirectory.dir("publish/$rid").get().asFile
        val library = layout.projectDirectory.file("out/$target").asFile
        inputs.files(coreSources).withPathSensitivity(PathSensitivity.RELATIVE)
        inputs.property("options", options.toList())
        outputs.file(library)
        commandLine(
            "dotnet", "publish", "PkhexBridge", "-c", "Release", "-r", rid,
            "-o", publishDir.path, *options,
        )
        doLast { publishDir.resolve(built).copyTo(library, overwrite = true) }
    }

val os = System.getProperty("os.name").lowercase()
val arm = System.getProperty("os.arch") in setOf("aarch64", "arm64")
val arch = if (arm) "arm64" else "x64"
val jnaArch = if (arm) "aarch64" else "x86-64"

// JNA finds a library on the classpath under <os>-<arch>/.
when {
    "mac" in os -> registerBridge("desktopBridge", "osx-$arch", "PkhexBridge.dylib", "desktop/darwin-$jnaArch/libPkhexBridge.dylib")
    "windows" in os -> registerBridge("desktopBridge", "win-$arch", "PkhexBridge.dll", "desktop/win32-$jnaArch/PkhexBridge.dll")
    else -> registerBridge("desktopBridge", "linux-$arch", "PkhexBridge.so", "desktop/linux-$jnaArch/libPkhexBridge.so")
}

// Android needs the NDK's compiler. `mise run setup-android` installs it.
val ndkVersion = libs.versions.android.ndk.get()
val ndkHost = when { "mac" in os -> "darwin-x86_64"; "windows" in os -> "windows-x86_64"; else -> "linux-x86_64" }
val exe = if ("windows" in os) ".exe" else ""
val ndkBin = "${System.getenv("ANDROID_HOME")}/ndk/$ndkVersion/toolchains/llvm/prebuilt/$ndkHost/bin"
registerBridge(
    "androidBridge", "android-arm64", "PkhexBridge.so", "android/arm64-v8a/libPkhexBridge.so",
    "-p:CppCompilerAndLinker=$ndkBin/clang$exe", "-p:ObjCopyName=$ndkBin/llvm-objcopy$exe",
)
tasks.named("androidBridge") {
    val jar = layout.buildDirectory.file("publish/android-arm64/dotnet-android-crypto.jar").get().asFile
    val bundled = file("out/android-java/dotnet-android-crypto.jar")
    outputs.file(bundled)
    doLast { jar.copyTo(bundled, overwrite = true) }
}

// iOS needs full Xcode. The library ships as a framework because App Store rules forbid bare dylibs.
val iosTargets = mapOf("iosDeviceBridge" to "ios-arm64", "iosSimulatorBridge" to "iossimulator-arm64")
iosTargets.forEach { (name, rid) ->
    registerBridge(name, rid, "PkhexBridge.dylib", "ios/$rid/PkhexBridge.framework/PkhexBridge")
}
tasks.register<Exec>("iosFramework") {
    group = "core"
    description = "Packs the iOS device and simulator libraries into core/out/ios/PkhexBridge.xcframework."
    dependsOn(iosTargets.keys)
    val out = file("out/ios")
    val frameworks = iosTargets.values.map { out.resolve("$it/PkhexBridge.framework") }
    val plist = file("ios-framework-Info.plist")
    val xcframework = out.resolve("PkhexBridge.xcframework")
    inputs.files(frameworks.map { it.resolve("PkhexBridge") }, plist)
    outputs.dir(xcframework)
    doFirst {
        xcframework.deleteRecursively()
        frameworks.forEach { plist.copyTo(it.resolve("Info.plist"), overwrite = true) }
    }
    commandLine(
        listOf("xcodebuild", "-create-xcframework") +
            frameworks.flatMap { listOf("-framework", it.path) } + listOf("-output", xcframework.path),
    )
}

tasks.register<Exec>("sampleSaves") {
    group = "core"
    description = "Generates sample save files in core/out/samples."
    inputs.files(coreSources).withPathSensitivity(PathSensitivity.RELATIVE)
    outputs.dir("out/samples")
    commandLine("dotnet", "run", "--project", "SampleSaves", "--", "out/samples")
}

val bridgeTest = tasks.register<Exec>("bridgeTest") {
    group = "verification"
    description = "Runs the C# bridge tests."
    commandLine("dotnet", "run", "--project", "PkhexBridge.Tests", "--", "-noColor")
}

tasks.named("check") { dependsOn(bridgeTest) }
