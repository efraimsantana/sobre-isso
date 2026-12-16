using System.Security.Claims;
using CnEndurance.Web.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace CnEndurance.Web.Infrastructure.Auth;

// Autorização baseada em recurso (§5). Uso numa página:
//   var r = await authorizationService.AuthorizeAsync(User, workout, WorkoutOperations.ViewDetails);
//   if (!r.Succeeded) return NotFound();   // preferir 404 para não revelar a existência do recurso
//   await authorizationService.AuthorizeAsync(User, new AthleteResource(athleteId), AthleteOperations.ViewData);
//   await authorizationService.AuthorizeAsync(User, template, CoachResourceOperations.Manage);

public static class WorkoutOperations
{
    public static readonly OperationAuthorizationRequirement ViewSummary = new() { Name = nameof(ViewSummary) };
    public static readonly OperationAuthorizationRequirement ViewDetails = new() { Name = nameof(ViewDetails) };
    public static readonly OperationAuthorizationRequirement Edit = new() { Name = nameof(Edit) };
    public static readonly OperationAuthorizationRequirement RegisterExecution = new() { Name = nameof(RegisterExecution) };
    public static readonly OperationAuthorizationRequirement Comment = new() { Name = nameof(Comment) };
    public static readonly OperationAuthorizationRequirement Review = new() { Name = nameof(Review) };
}

/// <summary>Recurso "dados de um atleta" (calendário, zonas, provas, carga).</summary>
public sealed record AthleteResource(Guid AthleteId);

public static class AthleteOperations
{
    public static readonly OperationAuthorizationRequirement ViewData = new() { Name = nameof(ViewData) };
    public static readonly OperationAuthorizationRequirement EditZones = new() { Name = nameof(EditZones) };
    public static readonly OperationAuthorizationRequirement ManageGoals = new() { Name = nameof(ManageGoals) };
    public static readonly OperationAuthorizationRequirement CreateWorkout = new() { Name = nameof(CreateWorkout) };
    /// <summary>Atleta cadastra treino no próprio calendário (CoachId == AthleteId).</summary>
    public static readonly OperationAuthorizationRequirement CreateOwnWorkout = new() { Name = nameof(CreateOwnWorkout) };
}

public static class CoachResourceOperations
{
    public static readonly OperationAuthorizationRequirement Manage = new() { Name = nameof(Manage) };
}

internal static class PrincipalExtensions
{
    public static Guid? UserId(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
}

public sealed class ScheduledWorkoutAuthorizationHandler(ICoachingAccess access)
    : AuthorizationHandler<OperationAuthorizationRequirement, ScheduledWorkout>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context,
        OperationAuthorizationRequirement requirement, ScheduledWorkout resource)
    {
        if (context.User.UserId() is not Guid userId) return;
        var ok = requirement.Name switch
        {
            nameof(WorkoutOperations.ViewSummary) => await access.CanViewWorkoutSummaryAsync(userId, resource),
            nameof(WorkoutOperations.ViewDetails) => await access.CanViewWorkoutDetailsAsync(userId, resource),
            nameof(WorkoutOperations.Edit) => await access.CanEditWorkoutAsync(userId, resource),
            nameof(WorkoutOperations.RegisterExecution) => access.CanRegisterExecution(userId, resource),
            nameof(WorkoutOperations.Comment) => await access.CanCommentAsync(userId, resource),
            nameof(WorkoutOperations.Review) => await access.CanReviewAsync(userId, resource),
            _ => false,
        };
        if (ok) context.Succeed(requirement);
    }
}

public sealed class AthleteAuthorizationHandler(ICoachingAccess access)
    : AuthorizationHandler<OperationAuthorizationRequirement, AthleteResource>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context,
        OperationAuthorizationRequirement requirement, AthleteResource resource)
    {
        if (context.User.UserId() is not Guid userId) return;
        var ok = requirement.Name switch
        {
            nameof(AthleteOperations.ViewData) => await access.CanViewAthleteDataAsync(userId, resource.AthleteId),
            nameof(AthleteOperations.EditZones) => await access.CanEditAthleteZonesAsync(userId, resource.AthleteId),
            nameof(AthleteOperations.ManageGoals) => await access.CanManageGoalsAsync(userId, resource.AthleteId),
            nameof(AthleteOperations.CreateWorkout) => context.User.IsInRole(Roles.Coach)
                                                       && await access.CanCreateWorkoutForAsync(userId, resource.AthleteId),
            nameof(AthleteOperations.CreateOwnWorkout) => context.User.IsInRole(Roles.Athlete)
                                                          && access.CanCreateOwnWorkout(userId, resource.AthleteId),
            _ => false,
        };
        if (ok) context.Succeed(requirement);
    }
}

public sealed class CoachOwnedAuthorizationHandler(ICoachingAccess access)
    : AuthorizationHandler<OperationAuthorizationRequirement, ICoachOwned>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context,
        OperationAuthorizationRequirement requirement, ICoachOwned resource)
    {
        if (context.User.UserId() is Guid userId
            && requirement.Name == nameof(CoachResourceOperations.Manage)
            && access.CanManageCoachResource(userId, resource))
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}

public static class Policies
{
    public const string Athlete = "Athlete";
    public const string Coach = "Coach";
    public const string Admin = "Admin";
}

public static class AuthorizationServiceCollectionExtensions
{
    public static IServiceCollection AddCnAuthorization(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddScoped<ICoachingAccess, CoachingAccess>();
        services.AddScoped<IAuthorizationHandler, ScheduledWorkoutAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, AthleteAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, CoachOwnedAuthorizationHandler>();
        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.Athlete, p => p.RequireRole(Roles.Athlete))
            .AddPolicy(Policies.Coach, p => p.RequireRole(Roles.Coach))
            .AddPolicy(Policies.Admin, p => p.RequireRole(Roles.Admin));
        return services;
    }
}
