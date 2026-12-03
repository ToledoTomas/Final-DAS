using InfusionesLitoral.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InfusionesLitoral.Infrastructure.Persistence.Configurations;

public class RolConfiguration : IEntityTypeConfiguration<Rol>
{
    public void Configure(EntityTypeBuilder<Rol> builder)
    {
        builder.ToTable("Roles");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.Nombre)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(r => r.AreaId)
            .IsRequired();

        builder.Property(r => r.SueldoBase)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(r => r.Activo)
            .IsRequired();

        builder.HasIndex(r => new { r.AreaId, r.Nombre })
            .IsUnique();

        // Clave alternativa necesaria para reforzar en BD que Empleado(RolId, AreaId) pertenezca a la misma área
        builder.HasAlternateKey(r => new { r.Id, r.AreaId });

        builder.HasOne(r => r.Area)
            .WithMany(a => a.Roles)
            .HasForeignKey(r => r.AreaId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
