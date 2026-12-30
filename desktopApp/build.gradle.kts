import org.jetbrains.compose.desktop.application.dsl.TargetFormat

plugins {
    alias(libs.plugins.kotlin.jvm)
    alias(libs.plugins.compose)
    alias(libs.plugins.compose.compiler)
}

kotlin { jvmToolchain(21) }

dependencies {
    implementation(project(":shared"))
    implementation(compose.desktop.currentOs)
}

compose.desktop.application {
    mainClass = "app.pkhexnative.MainKt"
    nativeDistributions {
        targetFormats(TargetFormat.Dmg, TargetFormat.Msi, TargetFormat.Deb)
        packageName = "PKHeX Native"
        packageVersion = "1.0.0"
        licenseFile = rootProject.file("LICENSE")
        // jdk.security.auth: FileKit's file dialog on Linux. The others: suggestRuntimeModules.
        modules("jdk.security.auth", "java.instrument", "jdk.unsupported")
        macOS { bundleID = "app.pkhexnative" }
    }
}
