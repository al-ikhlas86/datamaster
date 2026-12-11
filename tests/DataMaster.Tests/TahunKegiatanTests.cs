using DataMaster.Data;
using DataMaster.Data.Entities;
using DataMaster.Web.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DataMaster.Tests;

// Jadwal Kegiatan edisi Perusahaan memakai satu baris "tahun kegiatan" per tahun kalender yang dibuat
// otomatis. Menjaga: tahun berjalan selalu aktif tepat satu, idempoten, dan pergantian tahun benar.
public sealed class TahunKegiatanTests : IDisposable
{
    private readonly string _berkas = Path.Combine(Path.GetTempPath(), $"dm-tk-{Guid.NewGuid():N}.db");

    private DataMasterDbContext Buka() => new(new DbContextOptionsBuilder<DataMasterDbContext>().UseSqlite($"Data Source={_berkas}").Options);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _berkas, _berkas + "-wal", _berkas + "-shm" }) { try { File.Delete(f); } catch (IOException) { } }
    }

    private static TahunKegiatanService Layanan(DataMasterDbContext db) => new(db, new TahunAjaranKerjaService(db));

    [Fact]
    public async Task Membuat_tahun_berjalan_aktif_dan_idempoten()
    {
        using var db = Buka();
        db.Database.Migrate();
        var id1 = await Layanan(db).PastikanAsync(new DateTime(2026, 12, 11));
        var id2 = await Layanan(db).PastikanAsync(new DateTime(2026, 12, 12));

        Assert.Equal(id1, id2);
        var semua = await db.TahunAjaran.ToListAsync();
        var satu = Assert.Single(semua);
        Assert.Equal("2026", satu.Nama);
        Assert.True(satu.IsActive);
        Assert.Equal(id1, await new TahunAjaranKerjaService(db).GetKerjaIdAsync());
    }

    [Fact]
    public async Task Pergantian_tahun_mengaktifkan_tahun_baru_dan_menonaktifkan_yang_lama()
    {
        using var db = Buka();
        db.Database.Migrate();
        await Layanan(db).PastikanAsync(new DateTime(2026, 12, 31));
        var baru = await Layanan(db).PastikanAsync(new DateTime(2027, 1, 1));

        var aktif = await db.TahunAjaran.Where(t => t.IsActive).ToListAsync();
        var satu = Assert.Single(aktif);
        Assert.Equal(baru, satu.TahunAjaranId);
        Assert.Equal("2027", satu.Nama);
        Assert.Equal(2, await db.TahunAjaran.CountAsync());
        Assert.Equal(baru, await new TahunAjaranKerjaService(db).GetKerjaIdAsync());
    }

    [Fact]
    public async Task Tahun_lama_yang_dibuka_ulang_diaktifkan_kembali_tanpa_duplikat()
    {
        using var db = Buka();
        db.Database.Migrate();
        db.TahunAjaran.Add(new TahunAjaran { Nama = "2026", IsActive = false });
        db.TahunAjaran.Add(new TahunAjaran { Nama = "2025/2026", IsActive = true });
        await db.SaveChangesAsync();

        await Layanan(db).PastikanAsync(new DateTime(2026, 6, 1));

        Assert.Equal(1, await db.TahunAjaran.CountAsync(t => t.Nama == "2026"));
        var aktif = Assert.Single(await db.TahunAjaran.Where(t => t.IsActive).ToListAsync());
        Assert.Equal("2026", aktif.Nama);
    }

    [Theory]
    [InlineData("2026", true)]
    [InlineData("2025/2026", false)]
    [InlineData("26", false)]
    [InlineData("20a6", false)]
    [InlineData(null, false)]
    public void Nama_tahun_kegiatan_hanya_empat_digit(string? nama, bool diharapkan) =>
        Assert.Equal(diharapkan, TahunKegiatanService.NamaTahunKegiatan(nama));
}
