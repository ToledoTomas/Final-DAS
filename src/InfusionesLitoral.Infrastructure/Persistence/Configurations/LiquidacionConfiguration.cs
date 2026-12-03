using InfusionesLitoral.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InfusionesLitoral.Infrastructure.Persistence.Configurations;

public class LiquidacionConfiguration : IEntityTypeConfiguration<Liquidacion>
{
    public void Configure(EntityTypeBuilder<Liquidacion> builder)
    {
        builder.ToTable("Liquidaciones");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.EmpleadoId)
            .IsRequired();

        builder.Property(l => l.Anio)
            .IsRequired();

        builder.Property(l => l.Mes)
            .IsRequired();

        builder.Property(l => l.FechaLiquidacion)
            .IsRequired();

        builder.Property(l => l.AreaNombre)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(l => l.RolNombre)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(l => l.SueldoBase)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(l => l.TotalAdicionales)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(l => l.TotalHorasExtras)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(l => l.TotalDeducciones)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(l => l.TotalDescuentosDemoras)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(l => l.SueldoNeto)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.HasIndex(l => new { l.EmpleadoId, l.Anio, l.Mes })
            .IsUnique();

        builder.HasOne(l => l.Empleado)
            .WithMany()
            .HasForeignKey(l => l.EmpleadoId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(l => l.Detalles)
            .WithOne()
            .HasForeignKey(d => d.LiquidacionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(l => l.Detalles)
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
