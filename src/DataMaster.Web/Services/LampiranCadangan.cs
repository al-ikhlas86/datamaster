using Microsoft.Data.Sqlite;

namespace DataMaster.Web.Services;

// Lampiran dokumen ikut backup (2026-12-04): berkas di App_Data/uploads/dokumen (dokumen siswa, SK) diselipkan sebagai tabel ke dalam SALINAN database,
// lalu dikeluarkan lagi saat aplikasi menyala setelah pemulihan. Format berkas backup tetap SQLite biasa, jadi backup lama tetap bisa dipulihkan.
public static class LampiranCadangan
{
    private const string Tabel = "_LampiranCadangan";
    private static readonly string[] Jenis = [".pdf", ".jpg", ".jpeg", ".png"];

    private static bool Sah(string nama) => nama == Path.GetFileName(nama) && Jenis.Contains(Path.GetExtension(nama).ToLowerInvariant());

    private static async Task<SqliteConnection> BukaAsync(string db)
    {
        // Tanpa pool: berkas harus langsung lepas supaya bisa dibaca, dienkripsi, atau dihapus.
        var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = db, Pooling = false }.ToString());
        await c.OpenAsync();
        return c;
    }

    /// <summary>Selipkan lampiran ke salinan database. false = dilewati karena ukuran totalnya melebihi batas (salinan tidak diubah).</summary>
    public static async Task<bool> SertakanAsync(string salinanDb, string folder, long batasByte)
    {
        if (!Directory.Exists(folder)) return true;
        var berkas = Directory.GetFiles(folder).Where(f => Sah(Path.GetFileName(f))).ToList();
        if (berkas.Count == 0) return true;
        if (new FileInfo(salinanDb).Length + berkas.Sum(f => new FileInfo(f).Length) > batasByte) return false;

        await using var c = await BukaAsync(salinanDb);
        await using var tx = c.BeginTransaction();
        await using (var buat = c.CreateCommand())
        {
            buat.Transaction = tx;
            buat.CommandText = $"CREATE TABLE {Tabel} (Nama TEXT PRIMARY KEY, Isi BLOB NOT NULL)";
            await buat.ExecuteNonQueryAsync();
        }
        foreach (var f in berkas)
        {
            await using var isi = c.CreateCommand();
            isi.Transaction = tx;
            isi.CommandText = $"INSERT INTO {Tabel} (Nama, Isi) VALUES ($n, $i)";
            isi.Parameters.AddWithValue("$n", Path.GetFileName(f));
            isi.Parameters.AddWithValue("$i", await File.ReadAllBytesAsync(f));
            await isi.ExecuteNonQueryAsync();
        }
        await tx.CommitAsync();
        return true;
    }

    /// <summary>Bila database hasil pemulihan membawa lampiran, tulis kembali berkasnya lalu buang tabelnya. Mengembalikan jumlah berkas.</summary>
    public static async Task<int> PulihkanAsync(string db, string folder)
    {
        if (!File.Exists(db)) return 0;
        await using var c = await BukaAsync(db);
        await using var cek = c.CreateCommand();
        cek.CommandText = $"SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = '{Tabel}'";
        if (Convert.ToInt64(await cek.ExecuteScalarAsync()) == 0) return 0;

        Directory.CreateDirectory(folder);
        var jumlah = 0;
        await using (var baca = c.CreateCommand())
        {
            baca.CommandText = $"SELECT Nama, Isi FROM {Tabel}";
            await using var r = await baca.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                var nama = r.GetString(0);
                // Berkas backup berasal dari unggahan pengguna: nama yang mengandung jalur atau jenis lain diabaikan.
                if (!Sah(nama)) continue;
                await File.WriteAllBytesAsync(Path.Combine(folder, nama), r.GetFieldValue<byte[]>(1));
                jumlah++;
            }
        }
        await using var buang = c.CreateCommand();
        buang.CommandText = $"DROP TABLE {Tabel}; VACUUM;";
        await buang.ExecuteNonQueryAsync();
        return jumlah;
    }
}
