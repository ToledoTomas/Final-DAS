using InfusionesLitoral.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InfusionesLitoral.Infrastructure.Persistence.Configurations;

public class AsistenciaConfiguration : IEntityTypeConfiguration<Asistencia>
{
    public void Configure(EntityTypeBuilder<Asistencia> builder)
    {
        builder.ToTable("Asistencias");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.EmpleadoId)
            .IsRequired();

        builder.Property(a => a.Fecha)
            .IsRequired();

        builder.Property(a => a.HoraEntrada)
            .IsRequired();

        builder.Property(a => a.HoraSalida)
            .IsRequired();

        builder.HasIndex(a => new { a.EmpleadoId, a.Fecha })
            .IsUnique();

        builder.HasOne(a => a.Empleado)
            .WithMany()
            .HasForeignKey(a => a.EmpleadoId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
