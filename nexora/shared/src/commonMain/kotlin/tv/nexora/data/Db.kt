package tv.nexora.data

import androidx.room.ConstructedBy
import androidx.room.Dao
import androidx.room.Database
import androidx.room.Entity
import androidx.room.Index
import androidx.room.Insert
import androidx.room.OnConflictStrategy
import androidx.room.PrimaryKey
import androidx.room.Query
import androidx.room.RoomDatabase
import androidx.room.RoomDatabaseConstructor
import androidx.room.Transaction
import androidx.sqlite.driver.bundled.BundledSQLiteDriver
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.IO

@Entity(
    tableName = "item",
    indices = [Index("sourceId"), Index("kind", "groupName"), Index("kind", "search"), Index("epgId"), Index("mergeKey")],
)
data class Item(
    /** "kaynak|anahtar": yenilemeler arasında değişmez, favoriler buna bağlanır. */
    @PrimaryKey val id: String,
    val sourceId: String,
    val kind: Kind,
    /** Sağlayıcının özgün adı; temizlenen ad [title] alanında. */
    val name: String,
    val title: String,
    val year: Int?,
    val quality: String?,
    val mergeKey: String,
    val search: String,
    val groupName: String,
    val url: String,
    val logo: String?,
    val epgId: String?,
    val headers: String,
    val catchupDays: Int,
    val position: Int,
) {
    /** Yayın adresi şifre içerebilir; günlüklere sızmasın. */
    override fun toString() = "Item($id, $title)"

    /** Ekranlara verilen kopya: adres ve başlıklar yalnız oynatma anında veritabanından okunur. */
    fun forScreen() = copy(url = "", headers = "")
}

@Entity(tableName = "programme", primaryKeys = ["sourceId", "channel", "start"], indices = [Index("channel", "end")])
data class ProgrammeRow(
    val sourceId: String,
    val channel: String,
    val start: Long,
    val end: Long,
    val title: String,
    val description: String?,
)

data class GroupCount(val groupName: String, val count: Int)

@Dao
abstract class LibraryDao {
    @Insert(onConflict = OnConflictStrategy.REPLACE) abstract suspend fun insertItems(items: List<Item>)
    @Insert(onConflict = OnConflictStrategy.REPLACE) abstract suspend fun insertProgrammes(rows: List<ProgrammeRow>)
    @Query("DELETE FROM item WHERE sourceId = :sourceId") abstract suspend fun deleteItems(sourceId: String)
    @Query("DELETE FROM programme WHERE sourceId = :sourceId") abstract suspend fun deleteProgrammes(sourceId: String)

    /** Tek işlem: yarıda kalırsa önceki çalışan liste olduğu gibi kalır. */
    @Transaction
    open suspend fun replaceItems(sourceId: String, items: List<Item>) {
        deleteItems(sourceId)
        items.chunked(1000).forEach { insertItems(it) }
    }

    @Transaction
    open suspend fun replaceProgrammes(sourceId: String, rows: List<ProgrammeRow>) {
        deleteProgrammes(sourceId)
        rows.chunked(1000).forEach { insertProgrammes(it) }
    }

    @Transaction
    open suspend fun deleteSource(sourceId: String) {
        deleteItems(sourceId)
        deleteProgrammes(sourceId)
    }

    @Query("SELECT groupName, COUNT(*) AS count FROM item WHERE kind = :kind GROUP BY groupName ORDER BY MIN(position)")
    abstract suspend fun groups(kind: Kind): List<GroupCount>

    @Query("SELECT * FROM item WHERE kind = :kind AND groupName = :group ORDER BY position LIMIT 5000")
    abstract suspend fun inGroup(kind: Kind, group: String): List<Item>

    @Query("SELECT * FROM item WHERE sourceId = :sourceId AND kind = :kind ORDER BY position")
    abstract suspend fun bySource(sourceId: String, kind: Kind): List<Item>

    @Query("SELECT * FROM item WHERE id IN (:ids)") abstract suspend fun byIds(ids: List<String>): List<Item>

    @Query("SELECT * FROM item WHERE kind = :kind AND mergeKey = :key LIMIT 30")
    abstract suspend fun sameTitle(kind: Kind, key: String): List<Item>

    @Query("SELECT * FROM item WHERE search LIKE '%' || :text || '%' ORDER BY kind, LENGTH(search) LIMIT 120")
    abstract suspend fun search(text: String): List<Item>

    @Query("SELECT DISTINCT epgId FROM item WHERE sourceId = :sourceId AND kind = 'LIVE' AND epgId IS NOT NULL")
    abstract suspend fun epgIds(sourceId: String): List<String>

    @Query("SELECT * FROM programme WHERE channel IN (:channels) AND start <= :now AND `end` > :now")
    abstract suspend fun nowPlaying(channels: List<String>, now: Long): List<ProgrammeRow>

    @Query("SELECT * FROM programme WHERE sourceId = :sourceId AND channel = :channel AND `end` > :from ORDER BY start LIMIT 200")
    abstract suspend fun schedule(sourceId: String, channel: String, from: Long): List<ProgrammeRow>
}

@Database(entities = [Item::class, ProgrammeRow::class], version = 1)
@ConstructedBy(NexoraDbConstructor::class)
abstract class NexoraDb : RoomDatabase() {
    abstract fun library(): LibraryDao
}

@Suppress("NO_ACTUAL_FOR_EXPECT", "KotlinNoActualForExpect")
expect object NexoraDbConstructor : RoomDatabaseConstructor<NexoraDb> {
    override fun initialize(): NexoraDb
}

fun RoomDatabase.Builder<NexoraDb>.open(): NexoraDb =
    setDriver(BundledSQLiteDriver()).setQueryCoroutineContext(Dispatchers.IO).build()
