using DataMaster.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace DataMaster.Web.Services;

// Simpan utuh (2026-12-05): pekerjaan yang menyimpan lebih dari sekali dibungkus satu transaksi, supaya listrik mati atau galat di tengah tidak
// meninggalkan data setengah jadi. Bila pemanggil sudah membuka transaksi, commit diserahkan kepadanya.
public sealed class TransaksiBersama(IDbContextTransaction? milik) : IAsyncDisposable
{
    public Task CommitAsync() => milik?.CommitAsync() ?? Task.CompletedTask;
    public ValueTask DisposeAsync() => milik?.DisposeAsync() ?? ValueTask.CompletedTask;
}

public static class TransaksiBersamaExtensions
{
    public static async Task<TransaksiBersama> MulaiTransaksiAsync(this DataMasterDbContext db) =>
        new(db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync() : null);
}
