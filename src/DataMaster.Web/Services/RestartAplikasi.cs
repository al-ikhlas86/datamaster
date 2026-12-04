using System.Diagnostics;
using Microsoft.Extensions.Hosting.WindowsServices;

namespace DataMaster.Web.Services;

// "Menyalakan ulang" (2026-12-04, BUG NYATA: layar hitam setelah Setup Awal mode server). StopApplication() saja cukup bila berjalan sebagai anak proses
// Launcher (Launcher menjalankannya lagi), tetapi Windows Service yang berhenti secara NORMAL tidak dinyalakan lagi oleh Windows. Karena itu saat berjalan
// sebagai layanan, proses terpisah disiapkan untuk menjalankan "sc start" sampai berhasil.
public static class RestartAplikasi
{
    private const string NamaLayanan = "DataMasterWebService";

    public static void Minta(IHostApplicationLifetime lifetime)
    {
        if (WindowsServiceHelpers.IsWindowsService())
        {
            // sc start gagal selama layanan belum benar-benar berhenti; dicoba tiap 3 detik, paling lama sekitar 1,5 menit.
            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c for /l %i in (1,1,30) do @(ping -n 4 127.0.0.1 >nul & sc start {NamaLayanan} >nul && exit)",
                UseShellExecute = false,
                CreateNoWindow = true,
            });
        }
        lifetime.StopApplication();
    }
}
