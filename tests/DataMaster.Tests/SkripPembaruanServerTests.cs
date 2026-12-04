using System.Diagnostics;
using System.Text;
using DataMaster.Web.Services;
using Xunit;

namespace DataMaster.Tests;

// Skrip pemasang pembaruan server dijalankan SUNGGUHAN (PowerShell + robocopy) pada folder sementara; hanya layanan, jaringan, dan Task
// Scheduler yang diganti tiruan. Yang dibuktikan: listrik mati di tengah pemasangan tidak merusak cadangan, dan pemasangan dilanjutkan.
public class SkripPembaruanServerTests : IDisposable
{
    private readonly string _akar = Path.Combine(Path.GetTempPath(), $"uji-pembaruan-{Guid.NewGuid():N}");
    private string Install => Path.Combine(_akar, "app");
    private string Cadangan => Install + ".cadangan";
    private string Staging => Path.Combine(_akar, "update", "staging");
    private string Root => Path.Combine(_akar, "update");
    private string Penanda => Path.Combine(Root, "memasang-server.penanda");
    private string LogTugas => Path.Combine(_akar, "tugas.txt");

    public SkripPembaruanServerTests() => Directory.CreateDirectory(Root);
    public void Dispose() { try { Directory.Delete(_akar, true); } catch { /* folder sementara */ } }

    private static void Isi(string folder, string versi)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "app.txt"), versi);
    }

    private static string Baca(string folder) => File.ReadAllText(Path.Combine(folder, "app.txt"));

    private void Jalankan(bool sehat)
    {
        var tiruan = $$"""
            function Stop-Service { }
            function Start-Service { }
            function Get-Service { $o = New-Object psobject; $o | Add-Member -MemberType ScriptMethod -Name WaitForStatus -Value { } -PassThru }
            function Get-Process { }
            function Stop-Process { }
            function Start-Sleep { }
            function Invoke-WebRequest { if ({{(sehat ? "$true" : "$false")}}) { New-Object psobject -Property @{ StatusCode = 200 } } else { throw 'tidak menjawab' } }
            function schtasks.exe { Add-Content -LiteralPath '{{LogTugas}}' -Value ($args -join ' ') }

            """;
        var skrip = Path.Combine(_akar, "pasang.ps1");
        File.WriteAllText(skrip, tiruan + ServiceAutoUpdateHostedService.BuatSkrip(Root, Install, Staging, "9.9.9", 1), new UTF8Encoding(true));
        using var p = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -File \"{skrip}\"") { UseShellExecute = false, CreateNoWindow = true })!;
        Assert.True(p.WaitForExit(120_000), "skrip tidak selesai");
    }

    private bool TugasDihapus() => File.Exists(LogTugas) && File.ReadAllText(LogTugas).Contains("/Delete");

    [Fact]
    public void Pemasangan_biasa_berhasil_dan_membersihkan_diri()
    {
        Isi(Install, "lama");
        Isi(Staging, "baru");
        Jalankan(sehat: true);
        Assert.Equal("baru", Baca(Install));
        Assert.Equal("lama", Baca(Cadangan));
        Assert.False(File.Exists(Penanda));
        Assert.False(Directory.Exists(Staging));
        Assert.True(TugasDihapus());
    }

    [Fact]
    public void Dilanjutkan_setelah_terputus_tanpa_menimpa_cadangan()
    {
        Isi(Install, "setengah-jadi");
        Isi(Cadangan, "lama");
        Isi(Staging, "baru");
        File.WriteAllText(Penanda, "9.9.9");
        Jalankan(sehat: true);
        Assert.Equal("baru", Baca(Install));
        Assert.Equal("lama", Baca(Cadangan));
        Assert.False(File.Exists(Penanda));
    }

    [Fact]
    public void Dilanjutkan_tetapi_tidak_sehat_dipulihkan_ke_versi_lama()
    {
        Isi(Install, "setengah-jadi");
        Isi(Cadangan, "lama");
        Isi(Staging, "baru");
        File.WriteAllText(Penanda, "9.9.9");
        Jalankan(sehat: false);
        Assert.Equal("lama", Baca(Install));
        Assert.True(File.Exists(Path.Combine(Root, "gagal-9.9.9.flag")));
        Assert.False(File.Exists(Penanda));
    }

    [Fact]
    public void Tanpa_berkas_siap_pasang_tidak_mengubah_apa_pun()
    {
        Isi(Install, "lama");
        Jalankan(sehat: true);
        Assert.Equal("lama", Baca(Install));
        Assert.True(TugasDihapus());
    }
}
