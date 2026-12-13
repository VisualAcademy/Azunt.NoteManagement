using Azunt.Models.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Azunt.NoteManagement;

/// <summary>
/// NoteApp 종속성 주입 확장 메서드
/// </summary>
public static class NoteServicesRegistrationExtensions
{
    /// <summary>
    /// NoteApp 모듈의 서비스를 등록합니다.
    /// </summary>
    /// <param name="services">서비스 컬렉션</param>
    /// <param name="connectionString">기본 연결 문자열</param>
    /// <param name="mode">레포지토리 모드 (EfCore, Dapper, AdoNet)</param>
    /// <param name="dbContextLifetime">DbContext 수명 주기 (기본: Transient)</param>
    public static void AddDependencyInjectionContainerForNoteApp(
        this IServiceCollection services,
        string connectionString,
        RepositoryMode mode = Azunt.Models.Enums.RepositoryMode.EfCore,
        ServiceLifetime dbContextLifetime = ServiceLifetime.Transient)
    {
        services.TryAddSingleton<NoteManagementOptions>(provider =>
            NoteManagementOptions.FromConfiguration(provider.GetService<IConfiguration>()).Snapshot());

        switch (mode)
        {
            case RepositoryMode.EfCore:
                // EF Core 방식 등록
                services.AddDbContext<NoteDbContext>(
                    options => options.UseSqlServer(connectionString),
                    dbContextLifetime);

                services.AddTransient<INoteRepository>(provider => new NoteRepository(
                    provider.GetRequiredService<NoteDbContextFactory>(),
                    provider.GetRequiredService<ILoggerFactory>(), connectionString));
                services.AddTransient(provider => new NoteDbContextFactory(
                    provider.GetService<IConfiguration>(),
                    provider.GetRequiredService<NoteManagementOptions>()));
                break;

            case RepositoryMode.Dapper:
                // Dapper 방식 등록
                services.AddTransient<INoteRepository>(provider =>
                    new NoteRepositoryDapper(
                        connectionString,
                        provider.GetRequiredService<ILoggerFactory>(),
                        provider.GetRequiredService<NoteManagementOptions>()));
                break;

            case RepositoryMode.AdoNet:
                // ADO.NET 방식 등록
                services.AddTransient<INoteRepository>(provider =>
                    new NoteRepositoryAdoNet(
                        connectionString,
                        provider.GetRequiredService<ILoggerFactory>(),
                        provider.GetRequiredService<NoteManagementOptions>()));
                break;

            default:
                throw new InvalidOperationException(
                    $"Invalid repository mode '{mode}'. Supported modes: EfCore, Dapper, AdoNet.");
        }
    }
}