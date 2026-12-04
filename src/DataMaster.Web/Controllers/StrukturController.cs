using DataMaster.Data;
using DataMaster.Data.Entities;
using DataMaster.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace DataMaster.Web.Controllers;

public class StrukturIndexViewModel
{
    public List<BagianOrganisasi> Bagian { get; set; } = [];
    public List<JabatanOrganisasi> Jabatan { get; set; } = [];
    public DateOnly HariIni { get; set; }
}

public class StrukturJabatanViewModel
{
    public required JabatanOrganisasi Jabatan { get; set; }
    public List<BagianOrganisasi> Bagian { get; set; } = [];
    public List<PenugasanJabatan> Penugasan { get; set; } = [];
    public List<(int Id, string Nama)> Pegawai { get; set; } = [];
    public PenugasanJabatan? Diubah { get; set; }
    public DateOnly HariIni { get; set; }
}

// Struktur Organisasi: khusus Edisi Perusahaan (lihat Services/StrukturService.cs untuk aturannya).
[Authorize(Roles = "admin")]
[Route("struktur")]
public class StrukturController(DataMasterDbContext db, StrukturService struktur, DocumentStorageService docs, InstallTypeService edisi) : Controller
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (edisi.IsPendidikanModuleActive()) context.Result = NotFound();
    }

    private static DateOnly HariIni() => DateOnly.FromDateTime(DateTime.Now);

    private void Pesan(string? galat, string berhasil)
    {
        if (galat is null) TempData["message"] = berhasil;
        else TempData["error"] = galat;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index() => View(new StrukturIndexViewModel
    {
        Bagian = await db.BagianOrganisasi.OrderBy(b => b.Nama).ToListAsync(),
        Jabatan = await db.JabatanOrganisasi.Include(j => j.PenugasanList).ThenInclude(p => p.Guru).OrderBy(j => j.Nama).ToListAsync(),
        HariIni = HariIni(),
    });

    [HttpPost("ketua-yayasan")]
    public async Task<IActionResult> KetuaYayasan()
    {
        var (id, galat) = await struktur.PastikanKetuaYayasanAsync();
        if (galat is not null) TempData["error"] = galat;
        return RedirectToAction(nameof(Jabatan), new { id });
    }

    [HttpPost("bagian")]
    public async Task<IActionResult> SimpanBagian(int? id, string? nama)
    {
        Pesan(await struktur.SimpanBagianAsync(id, nama), "Bagian disimpan.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("bagian/{id:int}/hapus")]
    public async Task<IActionResult> HapusBagian(int id)
    {
        Pesan(await struktur.HapusBagianAsync(id), "Bagian dihapus.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("jabatan")]
    public async Task<IActionResult> SimpanJabatan(int? id, string? nama, int? bagian_id)
    {
        Pesan(await struktur.SimpanJabatanAsync(id, nama, bagian_id), "Jabatan disimpan.");
        return id is null ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Jabatan), new { id });
    }

    [HttpPost("jabatan/{id:int}/hapus")]
    public async Task<IActionResult> HapusJabatan(int id)
    {
        var galat = await struktur.HapusJabatanAsync(id);
        Pesan(galat, "Jabatan dihapus.");
        return galat is null ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Jabatan), new { id });
    }

    [HttpGet("jabatan/{id:int}")]
    public async Task<IActionResult> Jabatan(int id, int? ubah)
    {
        var jabatan = await db.JabatanOrganisasi.Include(j => j.Bagian).FirstOrDefaultAsync(j => j.JabatanOrganisasiId == id);
        if (jabatan is null) return NotFound("Jabatan tidak ditemukan.");
        var penugasan = await db.PenugasanJabatan.Include(p => p.Guru).Where(p => p.JabatanOrganisasiId == id).OrderByDescending(p => p.Mulai).ToListAsync();
        var diubah = penugasan.FirstOrDefault(p => p.PenugasanJabatanId == ubah);
        var pegawai = await db.Guru.Where(g => g.StatusAktif || (diubah != null && g.GuruId == diubah.GuruId)).OrderBy(g => g.Nama)
            .Select(g => new { g.GuruId, g.Nama }).ToListAsync();
        return View(new StrukturJabatanViewModel
        {
            Jabatan = jabatan,
            Bagian = await db.BagianOrganisasi.OrderBy(b => b.Nama).ToListAsync(),
            Penugasan = penugasan,
            Pegawai = pegawai.Select(g => (g.GuruId, g.Nama)).ToList(),
            Diubah = diubah,
            HariIni = HariIni(),
        });
    }

    [HttpPost("jabatan/{jabatanId:int}/penugasan")]
    public async Task<IActionResult> SimpanPenugasan(int jabatanId, int? id, int guru_id, DateOnly? mulai, DateOnly? selesai, string? nomor_sk, IFormFile? berkas, bool hapus_berkas)
    {
        var galat = await struktur.CekPenugasanAsync(id, jabatanId, guru_id, mulai, selesai, nomor_sk);
        if (galat is null && berkas is { Length: > 0 } && !docs.IsValidDocument(berkas)) galat = "Lampiran SK harus PDF, JPG, atau PNG, maksimal 2 MB.";
        if (galat is null)
        {
            var lama = id is null ? null : await db.PenugasanJabatan.Where(p => p.PenugasanJabatanId == id).Select(p => p.BerkasSk).FirstOrDefaultAsync();
            var baru = berkas is { Length: > 0 } ? await docs.SaveAsync(berkas) : null;
            galat = await struktur.SimpanPenugasanAsync(id, jabatanId, guru_id, mulai, selesai, nomor_sk, baru, hapus_berkas);
            // Berkas lama dibuang hanya setelah data tersimpan.
            if (galat is null && (baru is not null || hapus_berkas)) docs.Delete(lama);
            else if (galat is not null) docs.Delete(baru);
        }
        Pesan(galat, "Pemegang jabatan disimpan.");
        return RedirectToAction(nameof(Jabatan), new { id = jabatanId, ubah = galat is null ? null : id });
    }

    [HttpPost("penugasan/{id:int}/hapus")]
    public async Task<IActionResult> HapusPenugasan(int id)
    {
        var p = await db.PenugasanJabatan.FindAsync(id);
        if (p is null) return NotFound("Data tidak ditemukan.");
        var berkas = p.BerkasSk;
        db.PenugasanJabatan.Remove(p);
        await db.SaveChangesAsync();
        docs.Delete(berkas);
        TempData["message"] = "Riwayat jabatan dihapus.";
        return RedirectToAction(nameof(Jabatan), new { id = p.JabatanOrganisasiId });
    }

    [HttpGet("penugasan/{id:int}/sk")]
    public async Task<IActionResult> Sk(int id)
    {
        var nama = await db.PenugasanJabatan.Where(p => p.PenugasanJabatanId == id).Select(p => p.BerkasSk).FirstOrDefaultAsync();
        var path = docs.GetFullPath(nama);
        if (path is null) return NotFound("Lampiran SK tidak ditemukan.");
        Response.Headers.ContentDisposition = $"inline; filename=\"SK-{id}{Path.GetExtension(path)}\"";
        return File(await System.IO.File.ReadAllBytesAsync(path), DocumentStorageService.GetContentType(path));
    }
}
