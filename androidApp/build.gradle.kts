plugins {
    alias(libs.plugins.android.application)
    alias(libs.plugins.compose.compiler)
}

android {
    namespace = "app.pkhexnative"
    compileSdk {
        version = release(libs.versions.android.compileSdk.get().toInt()) {
            minorApiLevel = libs.versions.android.compileSdkMinor.get().toInt()
        }
    }
    ndkVersion = libs.versions.android.ndk.get()

    defaultConfig {
        applicationId = "app.pkhexnative"
        minSdk = libs.versions.android.minSdk.get().toInt()
        targetSdk = libs.versions.android.compileSdk.get().toInt()
        versionCode = 1
        versionName = "1.0.0"
        testInstrumentationRunner = "androidx.test.runner.AndroidJUnitRunner"
        // The PKHeX core is only built for 64-bit ARM.
        ndk { abiFilters += "arm64-v8a" }
    }
    sourceSets {
        getByName("main").jniLibs.directories.add(rootProject.file("core/out/android").path)
        getByName("androidTest").assets.directories.add(rootProject.file("core/out/samples").path)
    }
}

kotlin { jvmToolchain(21) }

dependencies {
    implementation(project(":shared"))
    implementation(libs.activity.compose)
    // Java half of .NET cryptography, needed as soon as the PKHeX library loads.
    implementation(files(rootProject.file("core/out/android-java/dotnet-android-crypto.jar")).builtBy(":core:androidBridge"))
    androidTestImplementation(libs.androidx.test.runner)
    androidTestImplementation(libs.androidx.test.junit)
}

tasks.configureEach {
    if (name.startsWith("merge") && name.endsWith("JniLibFolders")) dependsOn(":core:androidBridge")
    if (name.endsWith("AndroidTestAssets")) dependsOn(":core:sampleSaves")
}
