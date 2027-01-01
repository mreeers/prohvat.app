using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using ProhvatApp.Application.Achievements;
using ProhvatApp.Application.Auth.Services;
using ProhvatApp.Application.Common.Behaviors;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Application.Rides.Services;
using System.Reflection;

namespace ProhvatApp.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());
        services.AddSingleton<IRideLiveTracker, InMemoryRideLiveTracker>();
        services.AddScoped<IAchievementEvaluator, AchievementEvaluator>();
        services.AddSingleton<InMemoryOAuthFlowStore>();
        services.AddSingleton<IOAuthStateStore>(sp => sp.GetRequiredService<InMemoryOAuthFlowStore>());
        services.AddSingleton<IOAuthExchangeCodeStore>(sp => sp.GetRequiredService<InMemoryOAuthFlowStore>());
        services.AddSingleton<IExternalAuthProviderRegistry, ExternalAuthProviderRegistry>();

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly());
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        });

        return services;
    }
}
