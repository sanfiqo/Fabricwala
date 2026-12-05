using TextileConnect.Application.Common;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using TextileConnect.Application.Businesses;
using TextileConnect.Domain.Businesses;
using TextileConnect.Application.Files;
using TextileConnect.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Sanfiqo.Identity;

namespace TextileConnect.Api;

public static class BusinessEndpoints
{
    public static void MapBusinessEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/businesses").RequireAuthorization();
        group.MapGet("/onboarding/business-kinds", () => Results.Ok(BusinessOnboarding.Options))
            .RequireAuthorization(policy => policy.RequireRole("Retailer", "Manufacturer"))
            .Produces<IReadOnlyList<BusinessKindOption>>();
        group.MapPost("", async (BusinessCreateRequest request, ClaimsPrincipal principal, IBusinessDirectory directory, UserManager<ApplicationUser> users, MarketplaceDbContext db) =>
        {
            var user = await users.GetUserAsync(principal);
            var business = directory.Create(principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? "", request.ToBusiness(user?.PhoneNumber), request.Pincode);
            return Results.Created("/api/v1/businesses/me", Profile(business, db));
        }).RequireAuthorization(policy => policy.RequireRole("Retailer", "Manufacturer"));
        group.MapGet("/me", (ClaimsPrincipal principal, IBusinessDirectory directory, MarketplaceDbContext db) =>
            directory.GetForUser(principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? "") is { } business
                ? Results.Ok(Profile(business, db)) : Results.NotFound());
        group.MapPut("/me", (BusinessUpdate request, ClaimsPrincipal principal, IBusinessDirectory directory, MarketplaceDbContext db) =>
            directory.UpdateForUser(principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? "", b =>
            { b.DisplayName = request.DisplayName; b.Email = request.Email; }) is { } business
                ? Results.Ok(Profile(business, db)) : Results.NotFound());
        group.MapPost("/me/addresses", async (BusinessAddressRequest request, ClaimsPrincipal principal, IBusinessDirectory directory, MarketplaceDbContext db, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Line1) || request.Line1.Length > 200 || request.Line2?.Length > 200) return Results.BadRequest();
            var cityId = await PostalDirectory.RequireCityIdAsync(db, request.Pincode, ct);
            return Results.Ok(BusinessAddressResponse.From(directory.AddAddress(principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? "", request.ToEntity(cityId))));
        });
        group.MapGet("/me/addresses", (ClaimsPrincipal principal, IBusinessDirectory directory) =>
            Results.Ok(directory.ListAddresses(principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? "").Select(BusinessAddressResponse.From).ToList()));
        group.MapPut("/me/addresses/{id:long}/default", (long id, ClaimsPrincipal principal, IBusinessDirectory directory) =>
            directory.SetDefaultAddress(principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? "", id) is { } address
                ? Results.Ok(BusinessAddressResponse.From(address)) : Results.NotFound());
        group.MapPost("/me/documents", async (IFormFile file, string docType, ClaimsPrincipal principal, IBusinessDirectory directory, IFileStorage storage, MarketplaceDbContext db, CancellationToken ct) =>
        {
            var business = directory.GetForUser(principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? "");
            if (business is null || file.Length == 0) return Results.BadRequest();
            if (!Enum.TryParse<BusinessDocumentType>(docType, true, out var type)) return Results.BadRequest();
            if (file.Length > UploadRules.MaxDocumentBytes) throw new RuleViolationException("document_too_large", "The document must be 10 MB or smaller.", 413);
            var (kind, extension) = UploadRules.IdentifyDocument(await UploadRules.ReadHeadAsync(file, ct));
            if (kind is null) throw new RuleViolationException("document_invalid_type", "Upload a PDF, JPEG or PNG file.", 400);
            await using var stream = file.OpenReadStream();
            var key = await storage.SavePrivateAsync(stream, "document" + extension, ct);
            var document = new BusinessDocument { BusinessId = business.Id, DocumentType = type, FileKey = key };
            db.BusinessDocuments.Add(document); await db.SaveChangesAsync(ct);
            return Results.Ok(new { document.Id, document.BusinessId, document.DocumentType, document.Status, url = $"/api/v1/businesses/me/documents/{document.Id}" });
        });
        group.MapGet("/me/documents/{id:long}", async (long id, ClaimsPrincipal principal, ICurrentBusiness current, IFileStorage storage, MarketplaceDbContext db, CancellationToken ct) =>
        {
            var document = await db.BusinessDocuments.SingleOrDefaultAsync(x => x.Id == id && x.BusinessId == current.RequireBusinessId(), ct);
            if (document is null) return Results.NotFound();
            var stream = await storage.OpenPrivateAsync(document.FileKey, ct);
            return Results.File(stream, "application/octet-stream", Path.GetFileName(document.FileKey));
        });
        group.MapPost("/me/users", (StaffRequest request, ClaimsPrincipal principal, IBusinessDirectory directory) =>
            Results.Ok(StaffMemberResponse.From(directory.AddStaff(principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? "", request.UserId))));

        app.MapBusinessApprovalEndpoints();
    }

    internal static BusinessProfileResponse Profile(Business business, MarketplaceDbContext db)
    {
        var address = (from item in db.BusinessAddresses.AsNoTracking()
                       join city in db.Cities on item.CityId equals city.Id
                       join state in db.States on city.StateId equals state.Id
                       where item.BusinessId == business.Id && item.AddressType == AddressType.Registered
                       orderby item.Id
                       select new { item.Pincode, CityId = city.Id, City = city.Name, State = state.Name }).FirstOrDefault();
        return new(business.Id, business.BusinessType, business.LegalName, business.DisplayName,
            business.Gstin, business.Phone, business.Email, business.VerificationStatus, business.RejectionNote,
            business.CreatedAtUtc, business.UpdatedAtUtc, address?.Pincode, address?.CityId, address?.City, address?.State, business.OwnerName, business.BusinessKind);
    }

    public sealed record BusinessUpdate(string DisplayName, string? Email);
    public sealed record Rejection(string Note);
    public sealed record StaffRequest(string UserId);
}
