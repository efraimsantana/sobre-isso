using CnEndurance.Web.Domain;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Data;

/// <summary>
/// DbContext único da aplicação. Cada entidade tem sua configuração em Data/Configurations
/// (aplicadas automaticamente via ApplyConfigurationsFromAssembly). Nomes em snake_case (EFCore.NamingConventions).
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>(options), IDataProtectionKeyContext
{
    /// <summary>Chaves do Data Protection (cookies sobrevivem a restart/deploy).</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    // 4.1 Usuários, perfis e vínculo
    public DbSet<AthleteProfile> AthleteProfiles => Set<AthleteProfile>();
    public DbSet<AthleteZones> AthleteZones => Set<AthleteZones>();
    public DbSet<CoachProfile> CoachProfiles => Set<CoachProfile>();
    public DbSet<SolicitacaoTreinador> SolicitacoesTreinador => Set<SolicitacaoTreinador>();
    public DbSet<CoachingRelationship> CoachingRelationships => Set<CoachingRelationship>();
    public DbSet<AthleteGroup> AthleteGroups => Set<AthleteGroup>();
    public DbSet<AthleteGroupMember> AthleteGroupMembers => Set<AthleteGroupMember>();

    // 4.2 Catálogo, planos e prescrição
    public DbSet<WorkoutTemplate> WorkoutTemplates => Set<WorkoutTemplate>();
    public DbSet<TrainingPlan> TrainingPlans => Set<TrainingPlan>();
    public DbSet<TrainingPlanItem> TrainingPlanItems => Set<TrainingPlanItem>();
    public DbSet<ScheduledWorkout> ScheduledWorkouts => Set<ScheduledWorkout>();
    public DbSet<AssignmentBatch> AssignmentBatches => Set<AssignmentBatch>();
    public DbSet<PlanAssignment> PlanAssignments => Set<PlanAssignment>();

    // 4.3 Execução, feedback e carga
    public DbSet<WorkoutExecution> WorkoutExecutions => Set<WorkoutExecution>();
    public DbSet<WorkoutPhoto> WorkoutPhotos => Set<WorkoutPhoto>();
    public DbSet<WorkoutComment> WorkoutComments => Set<WorkoutComment>();
    public DbSet<CoachReview> CoachReviews => Set<CoachReview>();
    public DbSet<LoadAlert> LoadAlerts => Set<LoadAlert>();

    // 4.4 Provas e objetivos
    public DbSet<AthleteGoal> AthleteGoals => Set<AthleteGoal>();

    // 4.5 Notificações
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Tabelas do Identity também em snake_case (o IdentityDbContext fixa "AspNet*").
        builder.Entity<ApplicationUser>().ToTable("users");
        builder.Entity<ApplicationRole>().ToTable("roles");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("user_roles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("role_claims");

        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Enums gravados como texto: legível no banco e novos valores não exigem migration.
        var enums = typeof(AppDbContext).Assembly.GetTypes()
            .Where(t => t.IsEnum && t.Namespace?.StartsWith("CnEndurance.Web.Domain") == true)
            .Append(typeof(DayOfWeek));
        foreach (var e in enums)
            configurationBuilder.Properties(e).HaveConversion<string>().HaveMaxLength(40);
    }
}
