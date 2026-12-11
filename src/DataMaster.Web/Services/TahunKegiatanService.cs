using DataMaster.Data;
using DataMaster.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace DataMaster.Web.Services;

// Tahun Kegiatan (2026-12-11) - khusus Edisi Perusahaan (mis. Yayasan). Edisi ini tidak punya
// "tahun ajaran", tetapi Jadwal Kegiatan memakai tabel yang sama dengan Kalender Akademik
// (kalender_akademik) dan rantai Hub -> webview -> aplikasi mengelompokkan agenda per tahun
// AKTIF. Supaya rantai itu tidak perlu diubah, edisi Perusahaan memakai satu baris tahun per
// TAHUN KALENDER (Nama "2026", Januari-Desember) yang dibuat dan diaktifkan otomatis.
// Dipanggil: saat halaman Jadwal Kegiatan dibuka dan di awal tiap siklus sinkron ke Hub (agar
// pergantian tahun tetap terjadi walau tidak ada yang membuka halaman). Idempoten.
public class TahunKegiatanService(DataMasterDbContext db, TahunAjaranKerjaService kerja)
{
    // Nama tahun kegiatan = 4 digit tahun (beda dari tahun ajaran "YYYY/YYYY").
    public static bool NamaTahunKegiatan(string? nama) =>
        nama is { Length: 4 } && nama.All(char.IsAsciiDigit);

    public async Task<int> PastikanAsync(DateTime? sekarang = null, CancellationToken ct = default)
    {
        var tahun = (sekarang ?? DateTime.Now).Year.ToString();
        var semua = await db.TahunAjaran.ToListAsync(ct);
        var ini = semua.FirstOrDefault(t => t.Nama == tahun);
        var perluSimpan = false;

        if (ini is null)
        {
            ini = new TahunAjaran { Nama = tahun, IsActive = true, CreatedAt = DateTime.Now, UpdatedAt = DateTime.Now };
            db.TahunAjaran.Add(ini);
            perluSimpan = true;
        }
        else if (!ini.IsActive)
        {
            ini.IsActive = true;
            ini.UpdatedAt = DateTime.Now;
            perluSimpan = true;
        }

        // Hanya satu tahun yang aktif - dasar "tahun berjalan" di aplikasi.
        foreach (var lain in semua.Where(t => t.IsActive && !ReferenceEquals(t, ini)))
        {
            lain.IsActive = false;
            lain.UpdatedAt = DateTime.Now;
            perluSimpan = true;
        }

        if (perluSimpan) await db.SaveChangesAsync(ct);

        // Konteks kerja ikut tahun berjalan hanya saat tahun baru mulai aktif; selebihnya
        // dibiarkan (admin boleh membuka tahun lama lewat pilihan tahun di halaman).
        if (perluSimpan) await kerja.SetKerjaIdAsync(ini.TahunAjaranId);
        return ini.TahunAjaranId;
    }
}
