using DataMaster.Data;
using DataMaster.Data.Entities;
using DataMaster.Web.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DataMaster.Tests;

// Aturan Struktur Organisasi di SQLite sungguhan (migrasi asli).
public sealed class StrukturTests : IDisposable
{
    private readonly string _berkas = Path.Combine(Path.GetTempPath(), $"dm-struktur-{Guid.NewGuid():N}.db");
    private readonly DataMasterDbContext _db;
    private readonly StrukturService _s;

    public StrukturTests()
    {
        _db = new DataMasterDbContext(new DbContextOptionsBuilder<DataMasterDbContext>().UseSqlite($"Data Source={_berkas}").Options);
        _db.Database.Migrate();
        _s = new StrukturService(_db);
    }

    public void Dispose()
    {
        _db.Dispose();
        SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _berkas, _berkas + "-wal", _berkas + "-shm" }) { try { File.Delete(f); } catch (IOException) { } }
    }

    private static DateOnly T(int tahun, int bulan = 1, int hari = 1) => new(tahun, bulan, hari);

    private int Pegawai(string nama, bool aktif = true)
    {
        var g = new Guru { Nama = nama, Jabatan = JabatanGuru.karyawan, StatusAktif = aktif };
        _db.Guru.Add(g);
        _db.SaveChanges();
        return g.GuruId;
    }

    private async Task<int> Jabatan(string nama, int? bagian = null)
    {
        Assert.Null(await _s.SimpanJabatanAsync(null, nama, bagian));
        return _db.JabatanOrganisasi.Single(j => j.Nama == nama && j.BagianOrganisasiId == bagian).JabatanOrganisasiId;
    }

    [Fact]
    public async Task Ketua_Yayasan_satu_per_masa_tidak_bisa_diubah_dan_hanya_yang_aktif_dihitung()
    {
        var lama = await Jabatan("ketua yayasan"); // diketik sendiri: dijadikan jabatan bawaan
        var (id, galat) = await _s.PastikanKetuaYayasanAsync();
        Assert.Null(galat);
        Assert.Equal(lama, id);
        Assert.Equal(id, (await _s.PastikanKetuaYayasanAsync()).Id);
        Assert.Equal("Ketua Yayasan", _db.JabatanOrganisasi.Single().Nama);
        Assert.NotNull(await _s.SimpanJabatanAsync(id, "Nama Lain", null));

        var a = Pegawai("Ani");
        var b = Pegawai("Budi");
        Assert.Null(await _s.SimpanPenugasanAsync(null, id, a, T(2022), T(2025, 12, 31), null, null, false));
        Assert.NotNull(await _s.SimpanPenugasanAsync(null, id, b, T(2025, 6), null, null, null, false)); // masih masa Ani
        Assert.Null(await _s.SimpanPenugasanAsync(null, id, b, T(2026), null, null, null, false));
        Assert.Equal([b], await StrukturService.IdKetuaAktifAsync(_db, T(2026, 12, 4)));
        Assert.Equal([a], await StrukturService.IdKetuaAktifAsync(_db, T(2023)));

        _db.Guru.Single(g => g.GuruId == b).StatusAktif = false;
        _db.SaveChanges();
        Assert.Empty(await StrukturService.IdKetuaAktifAsync(_db, T(2026, 12, 4)));
    }

    [Fact]
    public void Status_dihitung_dari_masa_bakti()
    {
        var hari = T(2026, 6, 15);
        Assert.Equal(StatusPenugasan.AkanDatang, StrukturService.Status(T(2027), null, hari));
        Assert.Equal(StatusPenugasan.Aktif, StrukturService.Status(T(2025), null, hari));
        Assert.Equal(StatusPenugasan.Aktif, StrukturService.Status(T(2025), hari, hari));
        Assert.Equal(StatusPenugasan.Berakhir, StrukturService.Status(T(2020), T(2025), hari));
    }

    [Fact]
    public async Task Nama_kosong_dan_ganda_ditolak_hapus_bagian_tidak_menghapus_jabatan()
    {
        Assert.NotNull(await _s.SimpanBagianAsync(null, "   "));
        Assert.Null(await _s.SimpanBagianAsync(null, "  Sekretariat "));
        Assert.NotNull(await _s.SimpanBagianAsync(null, "sekretariat"));
        var bagian = _db.BagianOrganisasi.Single().BagianOrganisasiId;
        await Jabatan("Sekretaris", bagian);
        Assert.NotNull(await _s.SimpanJabatanAsync(null, "SEKRETARIS", bagian));
        Assert.NotNull(await _s.SimpanJabatanAsync(null, "Lain", 999));
        Assert.Null(await _s.HapusBagianAsync(bagian));
        Assert.Null(_db.JabatanOrganisasi.Single().BagianOrganisasiId);
    }

    [Fact]
    public async Task Penugasan_divalidasi_boleh_lebih_dari_satu_orang_dan_riwayat_melindungi_jabatan()
    {
        var j = await Jabatan("Bendahara");
        var a = Pegawai("Ani");
        var b = Pegawai("Budi");
        var keluar = Pegawai("Cici", aktif: false);

        Assert.NotNull(await _s.SimpanPenugasanAsync(null, j, 0, T(2026), null, null, null, false));
        Assert.NotNull(await _s.SimpanPenugasanAsync(null, j, a, null, null, null, null, false));
        Assert.NotNull(await _s.SimpanPenugasanAsync(null, j, a, T(2026), T(2025), null, null, false));
        Assert.NotNull(await _s.SimpanPenugasanAsync(null, j, keluar, T(2026), null, null, null, false));

        Assert.Null(await _s.SimpanPenugasanAsync(null, j, a, T(2020), T(2024, 12, 31), "SK/1", "x.pdf", false));
        Assert.Null(await _s.SimpanPenugasanAsync(null, j, a, T(2025), null, null, null, false)); // periode berikutnya
        Assert.NotNull(await _s.SimpanPenugasanAsync(null, j, a, T(2026), null, null, null, false)); // tumpang tindih
        Assert.Null(await _s.SimpanPenugasanAsync(null, j, b, T(2026), null, null, null, false)); // orang lain, jabatan sama
        Assert.Equal(3, _db.PenugasanJabatan.Count());

        var pertama = _db.PenugasanJabatan.Single(p => p.NomorSk == "SK/1");
        Assert.Null(await _s.SimpanPenugasanAsync(pertama.PenugasanJabatanId, j, a, T(2020), T(2023), "SK/1a", null, false));
        Assert.Equal("x.pdf", _db.PenugasanJabatan.Single(p => p.NomorSk == "SK/1a").BerkasSk); // lampiran tidak berubah
        Assert.Null(await _s.SimpanPenugasanAsync(pertama.PenugasanJabatanId, j, a, T(2020), T(2023), "SK/1a", null, true));
        Assert.Null(_db.PenugasanJabatan.Single(p => p.NomorSk == "SK/1a").BerkasSk);

        var lain = await Jabatan("Humas");
        Assert.NotNull(await _s.SimpanPenugasanAsync(pertama.PenugasanJabatanId, lain, a, T(2020), null, null, null, false)); // id milik jabatan lain
        Assert.NotNull(await _s.HapusJabatanAsync(j));
        Assert.Null(await _s.HapusJabatanAsync(lain));
    }
}
