import org.jetbrains.kotlin.gradle.dsl.JvmTarget

plugins {
    id("org.jetbrains.kotlin.multiplatform")
    id("com.android.library")
    id("org.jetbrains.kotlin.plugin.serialization")
    id("org.jetbrains.kotlin.plugin.compose")
    id("org.jetbrains.compose")
    id("com.google.devtools.ksp")
    id("androidx.room")
}

val ktor = "3.4.0"

kotlin {
    androidTarget { compilerOptions { jvmTarget.set(JvmTarget.JVM_17) } }
    // Yalnız testler ve arayüz görüntüleri için; dağıtılan bir masaüstü uygulaması değil.
    jvm { compilerOptions { jvmTarget.set(JvmTarget.JVM_17) } }
    compilerOptions { freeCompilerArgs.add("-Xexpect-actual-classes") }

    sourceSets {
        commonMain.dependencies {
            implementation(compose.runtime)
            implementation(compose.foundation)
            implementation(compose.material3)
            implementation(compose.ui)
            implementation(compose.components.resources)
            implementation("org.jetbrains.compose.material:material-icons-core:1.7.3")
            implementation("org.jetbrains.kotlinx:kotlinx-serialization-json:1.9.0")
            implementation("org.jetbrains.kotlinx:kotlinx-coroutines-core:1.10.2")
            implementation("org.jetbrains.kotlinx:kotlinx-datetime:0.7.1")
            implementation("io.ktor:ktor-client-core:$ktor")
            implementation("com.squareup.okio:okio:3.16.4")
            implementation("androidx.room:room-runtime:2.8.4")
            implementation("androidx.sqlite:sqlite-bundled:2.6.2")
            implementation("io.coil-kt.coil3:coil-compose:3.3.0")
            implementation("io.coil-kt.coil3:coil-network-ktor3:3.3.0")
            implementation("io.github.dokar3:quickjs-kt:1.0.5")
        }
        androidMain.dependencies {
            implementation("io.ktor:ktor-client-okhttp:$ktor")
            implementation("androidx.activity:activity-compose:1.12.4")
            val media3 = "1.9.2"
            implementation("androidx.media3:media3-exoplayer:$media3")
            implementation("androidx.media3:media3-exoplayer-hls:$media3")
            implementation("androidx.media3:media3-exoplayer-dash:$media3")
            implementation("androidx.media3:media3-exoplayer-rtsp:$media3")
            implementation("androidx.media3:media3-datasource-okhttp:$media3")
            implementation("androidx.media3:media3-ui:$media3")
        }
        jvmMain.dependencies {
            implementation("io.ktor:ktor-client-okhttp:$ktor")
            implementation("org.jetbrains.kotlinx:kotlinx-coroutines-swing:1.10.2")
        }
        jvmTest.dependencies {
            implementation(kotlin("test"))
            implementation(compose.desktop.currentOs)
            implementation("com.squareup.okhttp3:mockwebserver:5.3.2")
        }
    }
}

compose.resources { packageOfResClass = "tv.nexora.res" }

android {
    namespace = "tv.nexora.shared"
    compileSdk = 36
    defaultConfig { minSdk = 24 }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
}

room { schemaDirectory("$projectDir/schemas") }

dependencies {
    listOf("kspAndroid", "kspJvm").forEach {
        add(it, "androidx.room:room-compiler:2.8.4")
    }
}

tasks.withType<Test>().configureEach { maxParallelForks = 2 }
