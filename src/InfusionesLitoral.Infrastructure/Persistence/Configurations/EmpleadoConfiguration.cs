using InfusionesLitoral.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InfusionesLitoral.Infrastructure.Persistence.Configurations;

public class EmpleadoConfiguration : IEntityTypeConfiguration<Empleado>
{
    public void Configure(EntityTypeBuilder<Empleado> builder)
    {
        builder.ToTable("Empleados");

        builder.HasKey(e => e.Id);

        builder.Ignore(e => e.NombreCompleto);

        builder.Property(e => e.Legajo)
            .IsRequired();

        builder.Property(e => e.Dni)
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(e => e.Nombre)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.Apellido)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.FechaIngreso)
            .IsRequired();

        builder.Property(e => e.AreaId)
            .IsRequired();

        builder.Property(e => e.RolId)
            .IsRequired();

        builder.Property(e => e.Activo)
            .IsRequired();

        builder.HasIndex(e => e.Legajo)
            .IsUnique();

        builder.HasIndex(e => e.Dni)
            .IsUnique();

        builder.HasOne(e => e.Area)
            .WithMany()
            .HasForeignKey(e => e.AreaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Rol)
            .WithMany()
            .HasForeignKey(e => new { e.RolId, e.AreaId })
            .HasPrincipalKey(r => new { r.Id, r.AreaId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
