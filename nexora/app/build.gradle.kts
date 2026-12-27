plugins {
    id("com.android.application") version "8.8.2"
    id("org.jetbrains.kotlin.android") version "2.1.20"
    id("org.jetbrains.kotlin.plugin.compose") version "2.1.20"
}

android {
    namespace = "tv.nexora"
    compileSdk = 35
    defaultConfig {
        applicationId = "tv.nexora"
        minSdk = 26
        targetSdk = 35
        versionCode = 1
        versionName = "0.1"
    }
    buildFeatures { compose = true }
}

dependencies {
    implementation("io.coil-kt:coil-compose:2.7.0")
    testImplementation("org.json:json:20240303")
    implementation("androidx.activity:activity-compose:1.10.1")
    implementation("androidx.compose.foundation:foundation:1.7.8")
    implementation("androidx.compose.material3:material3:1.3.1")
    implementation("org.jetbrains.kotlinx:kotlinx-coroutines-android:1.8.0")
    implementation("androidx.lifecycle:lifecycle-runtime-compose:2.8.7")
    for (module in listOf("common", "exoplayer", "exoplayer-hls", "ui")) {
        implementation("androidx.media3:media3-$module:1.5.1")
    }
    testImplementation("junit:junit:4.13.2")
}
