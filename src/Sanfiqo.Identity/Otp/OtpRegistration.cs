using Sanfiqo.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Sanfiqo.Identity;

public static class OtpRegistration
{
    public static IServiceCollection AddOtpChallengeFoundation(this IServiceCollection services,
        IConfiguration configuration, string environmentName)
    {
        var policy = configuration.GetSection("Otp:Policy").Get<OtpPolicy>() ?? new OtpPolicy();
        var development = environmentName.Equals("Development", StringComparison.OrdinalIgnoreCase);
        policy.DevFixedCode = development ? "123456" : null;
        // A predictable Development code must not disable resend or abuse limits.
        policy.RelaxRateLimits = false;
        if (development)
        {
            policy.IpSendsPer15Minutes ??= 20;
            policy.IpSendsPer24Hours ??= 100;
        }
        var identityOptions = new SanfiqoIdentityOptions();
        configuration.GetSection(SanfiqoIdentityOptions.SectionName).Bind(identityOptions);
        policy.StorageHmacKey = configuration[identityOptions.OtpStorageHmacKeyConfiguration] ?? policy.StorageHmacKey;
        var policyErrors = policy.Validate();
        if (policyErrors.Count != 0)
            throw new InvalidOperationException("User OTP policy configuration is invalid: " + string.Join(" ", policyErrors));

        services.AddSingleton(policy);
        services.AddScoped<IOtpChallenges, OtpChallengeService>();
        services.AddScoped<IOtpChallengeStore, EfOtpChallengeStore>();
        services.AddDataProtection();

        var localEnvironment = environmentName.Equals("Development", StringComparison.OrdinalIgnoreCase)
            || environmentName.Equals("Testing", StringComparison.OrdinalIgnoreCase);
        var provider = configuration["Otp:Delivery:Provider"];
        if (string.IsNullOrWhiteSpace(provider)) provider = localEnvironment ? "Fake" : "Unconfigured";
        if (provider.Equals("Fake", StringComparison.OrdinalIgnoreCase))
        {
            if (!localEnvironment)
                throw new InvalidOperationException("The fake user OTP delivery adapter is restricted to Development/test.");
            services.AddSingleton<FakeOtpDelivery>();
            services.AddSingleton<IOtpDelivery>(sp => sp.GetRequiredService<FakeOtpDelivery>());
            services.AddSingleton<IOtpSender>(sp => sp.GetRequiredService<FakeOtpDelivery>());
            services.AddSingleton<ILocalOtpInspection>(sp => sp.GetRequiredService<FakeOtpDelivery>());
        }
        else if (provider.Equals("Msg91", StringComparison.OrdinalIgnoreCase))
        {
            AddMsg91Delivery(services, configuration);
        }
        else if (provider.Equals("Unconfigured", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IOtpDelivery, UnconfiguredOtpDelivery>();
            services.AddSingleton<IOtpSender>(sp => sp.GetRequiredService<UnconfiguredOtpDelivery>());
        }
        else
        {
            throw new InvalidOperationException("The configured user OTP delivery provider is not supported.");
        }

        return services;
    }

    private static void AddMsg91Delivery(IServiceCollection services, IConfiguration configuration)
    {
        var authKey = configuration["Otp:Msg91:AuthKey"]?.Trim();
        var templateId = configuration["Otp:Msg91:TemplateId"]?.Trim();
        var otpVariable = configuration["Otp:Msg91:OtpVariable"]?.Trim() ?? "OTP";
        if (string.IsNullOrWhiteSpace(authKey) || authKey.Contains('\r') || authKey.Contains('\n'))
            throw new InvalidOperationException("Configure a valid Otp:Msg91:AuthKey.");
        if (string.IsNullOrWhiteSpace(templateId))
            throw new InvalidOperationException("Configure Otp:Msg91:TemplateId with the approved SMS template ID.");
        if (otpVariable.Length == 0 || !otpVariable.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')
            || otpVariable.Equals("mobiles", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Configure Otp:Msg91:OtpVariable with the OTP field name in the SMS template.");

        const string clientName = "Sanfiqo.Identity.Msg91";
        services.AddHttpClient(clientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
            client.MaxResponseContentBufferSize = 16 * 1024;
        })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RemoveAllLoggers();

        services.AddScoped<Msg91OtpDelivery>(provider => new Msg91OtpDelivery(
            provider.GetRequiredService<IHttpClientFactory>().CreateClient(clientName), authKey, templateId, otpVariable));
        services.AddScoped<IOtpDelivery>(provider => provider.GetRequiredService<Msg91OtpDelivery>());
        services.AddScoped<IOtpSender>(provider => provider.GetRequiredService<Msg91OtpDelivery>());
    }
}
