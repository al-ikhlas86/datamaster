using DataMaster.Web.Services;
using Microsoft.Data.Sqlite;
using Xunit;

namespace DataMaster.Tests;

public sealed class LampiranCadanganTests : IDisposable
{
    private readonly string _akar = Directory.CreateTempSubdirectory("dm-lampiran-").FullName;

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_akar, true); } catch (IOException) { }
    }

    private string Db()
    {
        var path = Path.Combine(_akar, $"{Guid.NewGuid():N}.db");
        Jalankan(path, "CREATE TABLE Data (Nilai INTEGER); INSERT INTO Data VALUES (7)");
        return path;
    }

    private static long Jalankan(string db, string sql)
    {
        using var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = db, Pooling = false }.ToString());
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToInt64(cmd.ExecuteScalar() ?? 0L);
    }

    private static long AdaTabel(string db) => Jalankan(db, "SELECT COUNT(*) FROM sqlite_master WHERE name = '_LampiranCadangan'");

    [Fact]
    public async Task Lampiran_ikut_salinan_dan_kembali_utuh()
    {
        var asal = Directory.CreateDirectory(Path.Combine(_akar, "asal")).FullName;
        var tujuan = Path.Combine(_akar, "tujuan");
        File.WriteAllBytes(Path.Combine(asal, "a.pdf"), [1, 2, 3]);
        File.WriteAllBytes(Path.Combine(asal, "b.JPG"), [4]);
        File.WriteAllBytes(Path.Combine(asal, "c.exe"), [5]);
        var db = Db();

        Assert.True(await LampiranCadangan.SertakanAsync(db, asal, long.MaxValue));
        Assert.Equal(2, await LampiranCadangan.PulihkanAsync(db, tujuan));
        Assert.Equal([1, 2, 3], File.ReadAllBytes(Path.Combine(tujuan, "a.pdf")));
        Assert.True(File.Exists(Path.Combine(tujuan, "b.JPG")));
        Assert.False(File.Exists(Path.Combine(tujuan, "c.exe")));
        Assert.Equal(0, AdaTabel(db));
        Assert.Equal(7, Jalankan(db, "SELECT Nilai FROM Data"));
        Assert.Equal(0, await LampiranCadangan.PulihkanAsync(db, tujuan)); // backup tanpa lampiran / sudah dipulihkan
    }

    [Fact]
    public async Task Melebihi_batas_dilewati_dan_nama_berjalur_diabaikan()
    {
        var asal = Directory.CreateDirectory(Path.Combine(_akar, "asal")).FullName;
        File.WriteAllBytes(Path.Combine(asal, "besar.pdf"), new byte[200_000]);
        var db = Db();
        Assert.False(await LampiranCadangan.SertakanAsync(db, asal, 100_000));
        Assert.Equal(0, AdaTabel(db));

        Jalankan(db, "CREATE TABLE _LampiranCadangan (Nama TEXT PRIMARY KEY, Isi BLOB NOT NULL); INSERT INTO _LampiranCadangan VALUES ('..\\jahat.pdf', x'01'), ('../jahat2.pdf', x'01'), ('skrip.cmd', x'01')");
        var tujuan = Path.Combine(_akar, "tujuan");
        Assert.Equal(0, await LampiranCadangan.PulihkanAsync(db, tujuan));
        Assert.Empty(Directory.GetFiles(tujuan));
        Assert.False(File.Exists(Path.Combine(_akar, "jahat.pdf")) || File.Exists(Path.Combine(_akar, "jahat2.pdf")));
    }
}
