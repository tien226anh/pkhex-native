import org.jetbrains.kotlin.gradle.plugin.mpp.apple.XCFramework

plugins {
    alias(libs.plugins.kotlin.multiplatform)
    alias(libs.plugins.kotlin.serialization)
    alias(libs.plugins.compose)
    alias(libs.plugins.compose.compiler)
    alias(libs.plugins.android.library)
}

// Kotlin only looks for Xcode when iOS targets exist, so they are opt-in: -Pios=true.
val ios = providers.gradleProperty("ios").orNull.toBoolean()
val coreOut = rootProject.layout.projectDirectory.dir("core/out")

kotlin {
    jvmToolchain(21)
    jvm()
    android {
        namespace = "app.pkhexnative.shared"
        compileSdk {
            version = release(libs.versions.android.compileSdk.get().toInt()) {
                minorApiLevel = libs.versions.android.compileSdkMinor.get().toInt()
            }
        }
        minSdk = libs.versions.android.minSdk.get().toInt()
        androidResources.enable = true // for the pictures
    }

    if (ios) {
        val framework = XCFramework("Shared")
        listOf(iosArm64(), iosSimulatorArm64()).forEach { target ->
            target.compilations.getByName("main").cinterops.create("pkhex") {
                includeDirs(rootProject.file("core/include"))
            }
            // Static, so the pkx_ functions are resolved when Xcode links the app with PkhexBridge.framework.
            target.binaries.framework {
                baseName = "Shared"
                isStatic = true
                binaryOption("bundleId", "app.pkhexnative.shared")
                framework.add(this)
            }
        }
    }

    // Explicit because jnaMain below would otherwise switch the default source set layout off.
    applyDefaultHierarchyTemplate()

    sourceSets {
        commonMain.dependencies {
            implementation(libs.compose.runtime)
            implementation(libs.compose.foundation)
            implementation(libs.compose.material3)
            implementation(libs.compose.ui)
            implementation(libs.compose.resources)
            implementation(libs.navigationevent)
            implementation(libs.coroutines.core)
            implementation(libs.serialization.json)
            implementation(libs.filekit)
        }
        commonTest.dependencies {
            implementation(kotlin("test"))
        }

        // Desktop and Android both reach the C interface through JNA.
        val jnaMain = create("jnaMain") {
            dependsOn(commonMain.get())
            dependencies { compileOnly(libs.jna) }
        }
        jvmMain {
            dependsOn(jnaMain)
            resources.srcDir(coreOut.dir("desktop"))
            dependencies {
                implementation(libs.jna)
                implementation(libs.coroutines.swing)
            }
        }
        androidMain {
            dependsOn(jnaMain)
            dependencies { implementation("${libs.jna.get()}@aar") }
        }
        jvmTest.dependencies {
            implementation(compose.desktop.currentOs)
            implementation(libs.compose.uiTest)
        }
    }
}

compose.resources {
    packageOfResClass = "app.pkhexnative.resources"
    generateResClass = always
    // `mise run sprites` downloads the pictures. Without them the app shows text.
    val sprites = coreOut.dir("sprites")
    if (sprites.asFile.exists()) customDirectory("commonMain", provider { sprites })
}

tasks.named("jvmProcessResources") { dependsOn(":core:desktopBridge") }

tasks.named<Test>("jvmTest") {
    dependsOn(":core:sampleSaves")
    val samples = coreOut.dir("samples").asFile
    inputs.dir(samples)
    systemProperty("samples", samples.path)
    systemProperty("screenshots", layout.buildDirectory.dir("screenshots").get().asFile.path)
}
