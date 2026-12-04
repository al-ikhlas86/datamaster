namespace DataMaster.Data.Entities;

// Struktur Organisasi (2026-12-04), khusus Edisi Perusahaan: bagian -> jabatan -> pemegang jabatan dengan masa bakti dan SK.
// Nama jabatan diketik bebas, jadi TIDAK PERNAH memberi hak akses. Satu-satunya pengecualian adalah jabatan bawaan bertanda KetuaYayasan (dibuat lewat tombol
// tersendiri): pemegang aktifnya dikirim ke Hub dan mendapat hak Ketua Yayasan di aplikasi.
public class BagianOrganisasi
{
    public int BagianOrganisasiId { get; set; }
    public required string Nama { get; set; }

    public ICollection<JabatanOrganisasi> JabatanList { get; set; } = new List<JabatanOrganisasi>();
}

public class JabatanOrganisasi
{
    public int JabatanOrganisasiId { get; set; }
    public int? BagianOrganisasiId { get; set; }
    public required string Nama { get; set; }
    /// <summary>Jabatan bawaan: nama tidak bisa diubah, hanya satu pemegang pada satu masa.</summary>
    public bool KetuaYayasan { get; set; }

    public BagianOrganisasi? Bagian { get; set; }
    public ICollection<PenugasanJabatan> PenugasanList { get; set; } = new List<PenugasanJabatan>();
}

public class PenugasanJabatan
{
    public int PenugasanJabatanId { get; set; }
    public int JabatanOrganisasiId { get; set; }
    public int GuruId { get; set; }
    public DateOnly Mulai { get; set; }
    /// <summary>Kosong = belum ditentukan kapan berakhir.</summary>
    public DateOnly? Selesai { get; set; }
    public string? NomorSk { get; set; }
    /// <summary>Nama berkas lampiran SK di DocumentStorageService (di luar wwwroot).</summary>
    public string? BerkasSk { get; set; }

    public JabatanOrganisasi Jabatan { get; set; } = null!;
    public Guru Guru { get; set; } = null!;
}
