using DataMaster.Data;
using DataMaster.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace DataMaster.Web.Services;

public enum StatusPenugasan { AkanDatang, Aktif, Berakhir }

// Aturan Struktur Organisasi (Edisi Perusahaan). Setiap metode mengembalikan null bila berhasil, atau kalimat penolakan untuk ditampilkan.
public class StrukturService(DataMasterDbContext db)
{
    private const int MaksNama = 80;
    private const int MaksNomorSk = 80;
    public const string NamaKetuaYayasan = "Ketua Yayasan";

    public static StatusPenugasan Status(DateOnly mulai, DateOnly? selesai, DateOnly hariIni) =>
        mulai > hariIni ? StatusPenugasan.AkanDatang : selesai < hariIni ? StatusPenugasan.Berakhir : StatusPenugasan.Aktif;

    private static string Rapi(string? s) => string.Join(' ', (s ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static string? CekNama(string nama, string apa) =>
        nama == "" ? $"Nama {apa} wajib diisi." : nama.Length > MaksNama ? $"Nama {apa} maksimal {MaksNama} karakter." : null;

    /// <summary>Pemegang aktif jabatan Ketua Yayasan (pegawai nonaktif tidak dihitung).</summary>
    public static async Task<HashSet<int>> IdKetuaAktifAsync(DataMasterDbContext db, DateOnly hariIni, CancellationToken ct = default)
    {
        var daftar = await db.PenugasanJabatan.AsNoTracking().Where(p => p.Jabatan.KetuaYayasan && p.Guru.StatusAktif).ToListAsync(ct);
        return daftar.Where(p => Status(p.Mulai, p.Selesai, hariIni) == StatusPenugasan.Aktif).Select(p => p.GuruId).ToHashSet();
    }

    private static bool Tumpang(PenugasanJabatan p, DateOnly mulai, DateOnly? selesai) => p.Mulai <= (selesai ?? DateOnly.MaxValue) && mulai <= (p.Selesai ?? DateOnly.MaxValue);

    /// <summary>Jabatan bawaan Ketua Yayasan: dibuat sekali. Jabatan bernama sama yang sudah ada (diketik sendiri) dijadikan jabatan bawaan itu.</summary>
    public async Task<(int Id, string? Galat)> PastikanKetuaYayasanAsync()
    {
        var ada = await db.JabatanOrganisasi.FirstOrDefaultAsync(j => j.KetuaYayasan);
        if (ada is not null) return (ada.JabatanOrganisasiId, null);
        var semua = await db.JabatanOrganisasi.Include(j => j.PenugasanList).ToListAsync();
        var sama = semua.FirstOrDefault(j => string.Equals(j.Nama, NamaKetuaYayasan, StringComparison.OrdinalIgnoreCase));
        if (sama is not null && sama.PenugasanList.Any(a => sama.PenugasanList.Any(b => a != b && Tumpang(b, a.Mulai, a.Selesai))))
            return (sama.JabatanOrganisasiId, "Jabatan Ketua Yayasan yang ada punya lebih dari satu pemegang pada masa yang sama. Rapikan dulu tanggalnya.");
        var jabatan = sama ?? new JabatanOrganisasi { Nama = NamaKetuaYayasan };
        if (sama is null) db.JabatanOrganisasi.Add(jabatan);
        jabatan.Nama = NamaKetuaYayasan;
        jabatan.KetuaYayasan = true;
        await db.SaveChangesAsync();
        return (jabatan.JabatanOrganisasiId, null);
    }

    public async Task<string?> SimpanBagianAsync(int? id, string? namaMentah)
    {
        var nama = Rapi(namaMentah);
        if (CekNama(nama, "bagian") is { } galat) return galat;
        var semua = await db.BagianOrganisasi.ToListAsync();
        if (semua.Any(b => b.BagianOrganisasiId != id && string.Equals(b.Nama, nama, StringComparison.OrdinalIgnoreCase))) return $"Bagian \"{nama}\" sudah ada.";
        if (id is null) db.BagianOrganisasi.Add(new BagianOrganisasi { Nama = nama });
        else
        {
            var bagian = semua.FirstOrDefault(b => b.BagianOrganisasiId == id);
            if (bagian is null) return "Bagian tidak ditemukan.";
            bagian.Nama = nama;
        }
        await db.SaveChangesAsync();
        return null;
    }

    /// <summary>Menghapus bagian tidak menghapus jabatannya: jabatan pindah ke "Tanpa bagian".</summary>
    public async Task<string?> HapusBagianAsync(int id)
    {
        var bagian = await db.BagianOrganisasi.Include(b => b.JabatanList).FirstOrDefaultAsync(b => b.BagianOrganisasiId == id);
        if (bagian is null) return "Bagian tidak ditemukan.";
        foreach (var j in bagian.JabatanList) j.BagianOrganisasiId = null;
        db.BagianOrganisasi.Remove(bagian);
        await db.SaveChangesAsync();
        return null;
    }

    public async Task<string?> SimpanJabatanAsync(int? id, string? namaMentah, int? bagianId)
    {
        var nama = Rapi(namaMentah);
        if (CekNama(nama, "jabatan") is { } galat) return galat;
        if (bagianId is not null && !await db.BagianOrganisasi.AnyAsync(b => b.BagianOrganisasiId == bagianId)) return "Bagian tidak ditemukan.";
        var sebagian = await db.JabatanOrganisasi.Where(j => j.BagianOrganisasiId == bagianId).ToListAsync();
        if (sebagian.Any(j => j.JabatanOrganisasiId != id && string.Equals(j.Nama, nama, StringComparison.OrdinalIgnoreCase))) return $"Jabatan \"{nama}\" sudah ada di bagian itu.";
        if (id is null) db.JabatanOrganisasi.Add(new JabatanOrganisasi { Nama = nama, BagianOrganisasiId = bagianId });
        else
        {
            var jabatan = await db.JabatanOrganisasi.FindAsync(id);
            if (jabatan is null) return "Jabatan tidak ditemukan.";
            if (jabatan.KetuaYayasan) return "Jabatan Ketua Yayasan adalah jabatan bawaan dan tidak bisa diubah.";
            jabatan.Nama = nama;
            jabatan.BagianOrganisasiId = bagianId;
        }
        await db.SaveChangesAsync();
        return null;
    }

    /// <summary>Jabatan yang punya riwayat pemegang tidak bisa dihapus, supaya riwayat tidak hilang.</summary>
    public async Task<string?> HapusJabatanAsync(int id)
    {
        var jabatan = await db.JabatanOrganisasi.FindAsync(id);
        if (jabatan is null) return "Jabatan tidak ditemukan.";
        if (await db.PenugasanJabatan.AnyAsync(p => p.JabatanOrganisasiId == id)) return "Jabatan ini punya riwayat pemegang. Hapus dulu riwayatnya, atau biarkan sebagai arsip.";
        db.JabatanOrganisasi.Remove(jabatan);
        await db.SaveChangesAsync();
        return null;
    }

    public async Task<string?> CekPenugasanAsync(int? id, int jabatanId, int guruId, DateOnly? mulai, DateOnly? selesai, string? nomorSk)
    {
        var jabatan = await db.JabatanOrganisasi.AsNoTracking().FirstOrDefaultAsync(j => j.JabatanOrganisasiId == jabatanId);
        if (jabatan is null) return "Jabatan tidak ditemukan.";
        var lama = id is null ? null : await db.PenugasanJabatan.AsNoTracking().FirstOrDefaultAsync(p => p.PenugasanJabatanId == id);
        if (id is not null && (lama is null || lama.JabatanOrganisasiId != jabatanId)) return "Data pemegang jabatan tidak ditemukan.";
        var pegawai = await db.Guru.AsNoTracking().FirstOrDefaultAsync(g => g.GuruId == guruId);
        if (pegawai is null) return "Pilih pegawai.";
        // Riwayat pegawai yang sudah nonaktif tetap boleh dikoreksi, tetapi tidak boleh ditugaskan baru.
        if (!pegawai.StatusAktif && lama?.GuruId != guruId) return "Pegawai nonaktif tidak bisa diberi jabatan.";
        if (mulai is not { } m) return "Tanggal mulai wajib diisi.";
        if (selesai < m) return "Tanggal selesai tidak boleh sebelum tanggal mulai.";
        if ((nomorSk ?? "").Trim().Length > MaksNomorSk) return $"Nomor SK maksimal {MaksNomorSk} karakter.";
        var lain = await db.PenugasanJabatan.AsNoTracking()
            .Where(p => p.JabatanOrganisasiId == jabatanId && p.GuruId == guruId && p.PenugasanJabatanId != (id ?? 0)).ToListAsync();
        if (jabatan.KetuaYayasan && (await db.PenugasanJabatan.AsNoTracking().Where(p => p.JabatanOrganisasiId == jabatanId && p.PenugasanJabatanId != (id ?? 0)).ToListAsync())
                .Any(p => Tumpang(p, m, selesai)))
            return "Hanya ada satu Ketua Yayasan pada satu masa. Isi tanggal selesai ketua sebelumnya dulu.";
        if (lain.Any(p => Tumpang(p, m, selesai))) return "Pegawai ini sudah memegang jabatan yang sama pada masa bakti yang bertumpang tindih.";
        return null;
    }

    /// <summary>Simpan setelah <see cref="CekPenugasanAsync"/> lolos. berkasBaru null = lampiran tidak diubah.</summary>
    public async Task<string?> SimpanPenugasanAsync(int? id, int jabatanId, int guruId, DateOnly? mulai, DateOnly? selesai, string? nomorSk, string? berkasBaru, bool hapusBerkas)
    {
        if (await CekPenugasanAsync(id, jabatanId, guruId, mulai, selesai, nomorSk) is { } galat) return galat;
        var p = id is null ? new PenugasanJabatan { JabatanOrganisasiId = jabatanId } : await db.PenugasanJabatan.FirstAsync(x => x.PenugasanJabatanId == id);
        if (id is null) db.PenugasanJabatan.Add(p);
        p.GuruId = guruId;
        p.Mulai = mulai!.Value;
        p.Selesai = selesai;
        p.NomorSk = string.IsNullOrWhiteSpace(nomorSk) ? null : nomorSk.Trim();
        if (berkasBaru is not null) p.BerkasSk = berkasBaru;
        else if (hapusBerkas) p.BerkasSk = null;
        await db.SaveChangesAsync();
        return null;
    }
}
