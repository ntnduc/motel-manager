using FluentValidation;
using HomeTour.Application.Auth;
using HomeTour.Application.Clients;
using HomeTour.Application.ContractClients;
using HomeTour.Application.Contracts;
using HomeTour.Application.ContractServices;
using HomeTour.Application.Files;
using HomeTour.Application.Homepage;
using HomeTour.Application.Invoices;
using HomeTour.Application.Jobs;
using HomeTour.Application.Locations;
using HomeTour.Application.Payments;
using HomeTour.Application.Profile;
using HomeTour.Application.Properties;
using HomeTour.Application.Reports;
using HomeTour.Application.Rooms;
using HomeTour.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace HomeTour.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IServiceCatalogService, ServiceCatalogService>();
        services.AddScoped<IPropertyServiceManager, PropertyServiceManager>();
        services.AddScoped<IPropertyService, PropertyAppService>();
        services.AddScoped<IRoomService, RoomAppService>();
        services.AddScoped<IContractChangeLogWriter, ContractChangeLogWriter>();
        services.AddScoped<PreInvoiceContractMover>();
        services.AddScoped<IContractService, ContractService>();
        services.AddScoped<IContractClientService, ContractClientService>();
        services.AddScoped<IContractServiceItemService, ContractServiceItemService>();
        services.AddScoped<MeterReadingWriter>();
        services.AddScoped<IInvoiceService, InvoiceService>();
        services.AddScoped<IInvoicePaymentService, InvoicePaymentService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IStatusSyncService, StatusSyncService>();
        services.AddScoped<IHomepageService, HomepageService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IFileService, FileService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<ILocationService, LocationService>();
        services.AddScoped<IClientService, ClientService>();
        return services;
    }
}
