using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CnEndurance.Web.Data.Configurations;

/// <summary>Os papéis Athlete, Coach e Admin são semeados pelas migrations (ids fixos).</summary>
public class ApplicationRoleConfiguration : IEntityTypeConfiguration<ApplicationRole>
{
    public static readonly Guid AthleteRoleId = Guid.Parse("0193f000-0000-7000-8000-000000000001");
    public static readonly Guid CoachRoleId = Guid.Parse("0193f000-0000-7000-8000-000000000002");
    public static readonly Guid AdminRoleId = Guid.Parse("0193f000-0000-7000-8000-000000000003");

    public void Configure(EntityTypeBuilder<ApplicationRole> b)
    {
        b.HasData(
            new ApplicationRole { Id = AthleteRoleId, Name = Roles.Athlete, NormalizedName = "ATHLETE", ConcurrencyStamp = "athlete" },
            new ApplicationRole { Id = CoachRoleId, Name = Roles.Coach, NormalizedName = "COACH", ConcurrencyStamp = "coach" },
            new ApplicationRole { Id = AdminRoleId, Name = Roles.Admin, NormalizedName = "ADMIN", ConcurrencyStamp = "admin" });
    }
}
