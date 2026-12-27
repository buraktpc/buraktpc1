package tv.nexora

import android.content.Context
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.Base64
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

/** Only source references are persisted. Stream contents stay in memory. */
internal class Vault(context: Context) {
    private val store = context.getSharedPreferences("sources", Context.MODE_PRIVATE)
    private val key by lazy {
        val keys = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        val alias = "jadeh.sources.v1"
        keys.getKey(alias, null) as? SecretKey ?: KeyGenerator.getInstance("AES", "AndroidKeyStore").run {
            init(KeyGenParameterSpec.Builder(alias, KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).build())
            generateKey()
        }
    }
    fun save(name: String, value: String) {
        val cipher = Cipher.getInstance("AES/GCM/NoPadding")
        cipher.init(Cipher.ENCRYPT_MODE, key)
        cipher.updateAAD(name.toByteArray())
        check(cipher.iv.size == 12)
        val packed = cipher.iv + cipher.doFinal(value.toByteArray())
        check(store.edit().putString(name, Base64.encodeToString(packed, Base64.NO_WRAP)).commit())
    }
    fun read(name: String): String? {
        val data = store.getString(name, null) ?: return null
        val bytes = Base64.decode(data, Base64.NO_WRAP)
        val cipher = Cipher.getInstance("AES/GCM/NoPadding")
        cipher.init(Cipher.DECRYPT_MODE, key, GCMParameterSpec(128, bytes, 0, 12))
        cipher.updateAAD(name.toByteArray())
        return String(cipher.doFinal(bytes, 12, bytes.size - 12), Charsets.UTF_8)
    }
    fun clear() = store.edit().clear().apply()
}
