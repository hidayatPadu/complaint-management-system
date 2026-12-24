using ComplaintManagementSystem.Backend.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace ComplaintManagementSystem.Backend.Data.Queries;

internal static class CompiledQueries
{
    public static readonly Func<AppDbContext, Guid, CancellationToken, Task<bool>> IsPelajarActiveAsync =
        EF.CompileAsyncQuery(
            (AppDbContext db, Guid pelajarId, CancellationToken cancellationToken) =>
                db.Pelajar
                    .AsNoTracking()
                    .Any(pelajar => pelajar.Id == pelajarId && pelajar.IsActive));

    public static readonly Func<AppDbContext, Guid, CancellationToken, Task<bool>> IsAdminActiveAsync =
        EF.CompileAsyncQuery(
            (AppDbContext db, Guid adminId, CancellationToken cancellationToken) =>
                db.Admin
                    .AsNoTracking()
                    .Any(admin => admin.Id == adminId && admin.IsActive));

    public static readonly Func<AppDbContext, string, CancellationToken, Task<Pelajar?>> GetPelajarByEmailAsync =
        EF.CompileAsyncQuery(
            (AppDbContext db, string email, CancellationToken cancellationToken) =>
                db.Pelajar
                    .AsNoTracking()
                    .FirstOrDefault(pelajar => pelajar.Email == email));

    public static readonly Func<AppDbContext, string, CancellationToken, Task<Pelajar?>> GetPelajarByNoMatrikAsync =
        EF.CompileAsyncQuery(
            (AppDbContext db, string noMatrik, CancellationToken cancellationToken) =>
                db.Pelajar
                    .AsNoTracking()
                    .FirstOrDefault(pelajar => pelajar.NoMatrik == noMatrik));

    public static readonly Func<AppDbContext, string, CancellationToken, Task<Admin?>> GetAdminByEmailAsync =
        EF.CompileAsyncQuery(
            (AppDbContext db, string email, CancellationToken cancellationToken) =>
                db.Admin
                    .AsNoTracking()
                    .FirstOrDefault(admin => admin.Email == email));

    public static readonly Func<AppDbContext, Guid, string, CancellationToken, Task<StudentAduanRow?>>
        GetStudentAduanByIdRujukanAsync = EF.CompileAsyncQuery(
            (AppDbContext db, Guid pelajarId, string idRujukan, CancellationToken cancellationToken) =>
                db.AduanPelajar
                    .AsNoTracking()
                    .Where(aduan => aduan.PelajarId == pelajarId && aduan.IdRujukan == idRujukan)
                    .Select(aduan => new StudentAduanRow(
                        aduan.Id,
                        aduan.IdRujukan,
                        aduan.PelajarId,
                        aduan.Description,
                        aduan.Status,
                        aduan.CatatanAdmin,
                        aduan.GambarPath != null,
                        aduan.CreatedAtUtc,
                        aduan.UpdatedAtUtc))
                    .FirstOrDefault());

    public static readonly Func<AppDbContext, string, CancellationToken, Task<AdminAduanRow?>>
        GetAdminAduanByIdRujukanAsync = EF.CompileAsyncQuery(
            (AppDbContext db, string idRujukan, CancellationToken cancellationToken) =>
                db.AduanPelajar
                    .AsNoTracking()
                    .Where(aduan => aduan.IdRujukan == idRujukan)
                    .Select(aduan => new AdminAduanRow(
                        aduan.Id,
                        aduan.IdRujukan,
                        aduan.PelajarId,
                        aduan.Pelajar.NoMatrik,
                        aduan.Pelajar.Nama,
                        aduan.Description,
                        aduan.Status,
                        aduan.CatatanAdmin,
                        aduan.GambarPath != null,
                        aduan.CreatedAtUtc,
                        aduan.UpdatedAtUtc,
                        aduan.RowVersion,
                        aduan.UpdatedByAdminId))
                    .FirstOrDefault());

    public static readonly Func<AppDbContext, Guid, string, CancellationToken, Task<GambarMetadataRow?>>
        GetStudentAduanGambarMetadataAsync = EF.CompileAsyncQuery(
            (AppDbContext db, Guid pelajarId, string idRujukan, CancellationToken cancellationToken) =>
                db.AduanPelajar
                    .AsNoTracking()
                    .Where(aduan =>
                        aduan.PelajarId == pelajarId &&
                        aduan.IdRujukan == idRujukan &&
                        aduan.GambarPath != null &&
                        aduan.GambarContentType != null)
                    .Select(aduan => new GambarMetadataRow(
                        aduan.GambarPath!,
                        aduan.GambarContentType!))
                    .FirstOrDefault());

    public static readonly Func<AppDbContext, string, CancellationToken, Task<GambarMetadataRow?>>
        GetAdminAduanGambarMetadataAsync = EF.CompileAsyncQuery(
            (AppDbContext db, string idRujukan, CancellationToken cancellationToken) =>
                db.AduanPelajar
                    .AsNoTracking()
                    .Where(aduan =>
                        aduan.IdRujukan == idRujukan &&
                        aduan.GambarPath != null &&
                        aduan.GambarContentType != null)
                    .Select(aduan => new GambarMetadataRow(
                        aduan.GambarPath!,
                        aduan.GambarContentType!))
                    .FirstOrDefault());

    internal sealed record StudentAduanRow(
        Guid Id,
        string IdRujukan,
        Guid PelajarId,
        string Description,
        StatusAduan Status,
        string? CatatanAdmin,
        bool AdaGambar,
        DateTime CreatedAtUtc,
        DateTime? UpdatedAtUtc);

    internal sealed record AdminAduanRow(
        Guid Id,
        string IdRujukan,
        Guid PelajarId,
        string PelajarNoMatrik,
        string PelajarNama,
        string Description,
        StatusAduan Status,
        string? CatatanAdmin,
        bool AdaGambar,
        DateTime CreatedAtUtc,
        DateTime? UpdatedAtUtc,
        byte[] RowVersion,
        Guid? UpdatedByAdminId);

    internal sealed record GambarMetadataRow(
        string GambarPath,
        string GambarContentType);
}

