import org.gradle.api.tasks.testing.logging.TestExceptionFormat
import org.gradle.api.tasks.testing.logging.TestLogEvent

plugins {
    alias(libs.plugins.android.application)
    id("de.mannodermaus.android-junit5") version "1.11.2.0"
    alias(libs.plugins.kotlin.android)
}

android {
    namespace = "com.example.dairemote_app"
    compileSdk = 35

    defaultConfig {
        applicationId = "com.example.dairemote_app"
        minSdk = 24
        targetSdk = 34
        versionCode = 1
        versionName = "1.0"

        testInstrumentationRunner = "androidx.test.runner.AndroidJUnitRunner"
    }

    buildFeatures {
        viewBinding = true
    }

    buildTypes {
        release {
            isMinifyEnabled = false
            proguardFiles(
                getDefaultProguardFile("proguard-android-optimize.txt"),
                "proguard-rules.pro"
            )
        }
    }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_1_8
        targetCompatibility = JavaVersion.VERSION_1_8
    }
    kotlinOptions {
        jvmTarget = "1.8"
    }
}

val mockitoAgent = configurations.create("mockitoAgent")

dependencies {
    implementation(libs.appcompat)
    implementation(libs.lifecycle.process)
    implementation(libs.material)
    implementation(libs.activity)
    implementation(libs.constraintlayout)
    implementation(libs.recyclerview)
    implementation(libs.core.ktx)
    implementation(libs.jmdns)
    implementation(libs.swiperefreshlayout)
    implementation(libs.navigation.fragment.ktx)
    implementation(libs.navigation.ui.ktx)
    implementation(libs.lifecycle.viewmodel.ktx)
    implementation(libs.lifecycle.livedata.ktx)

    testImplementation(libs.junit)
    testImplementation(libs.junit.jupiter)
    testImplementation(libs.mockito.core)
    testImplementation("org.mockito:mockito-junit-jupiter:5.18.0")
    testRuntimeOnly(libs.junit.platform.launcher)
    testRuntimeOnly(libs.junit.vintage.engine)
    mockitoAgent(libs.mockito.core) { isTransitive = false }

    androidTestImplementation(libs.ext.junit)
    androidTestImplementation(libs.espresso.core)
}

class MockitoAgentArgumentProvider(
    @get:InputFiles
    @get:PathSensitive(PathSensitivity.NONE)
    val agentJar: FileCollection
) : CommandLineArgumentProvider {
    override fun asArguments(): Iterable<String> =
        listOf("-javaagent:${agentJar.singleFile.absolutePath}")
}

// Built-in Test Logging & Mockito Agent (Configuration Cache safe)
tasks.withType<Test>().configureEach {
    jvmArgumentProviders.add(MockitoAgentArgumentProvider(mockitoAgent))
    testLogging {
        events(
            TestLogEvent.PASSED,
            TestLogEvent.SKIPPED,
            TestLogEvent.FAILED
        )
        exceptionFormat = TestExceptionFormat.FULL
        showExceptions = true
        showCauses = true
        showStackTraces = true
        showStandardStreams = true
    }
}