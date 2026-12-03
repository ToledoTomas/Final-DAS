using InfusionesLitoral.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InfusionesLitoral.Infrastructure.Persistence.Configurations;

public class FeriadoConfiguration : IEntityTypeConfiguration<Feriado>
{
    public void Configure(EntityTypeBuilder<Feriado> builder)
    {
        builder.ToTable("Feriados");

        builder.HasKey(f => f.Id);

        builder.Property(f => f.Fecha)
            .IsRequired();

        builder.Property(f => f.Descripcion)
            .IsRequired()
            .HasMaxLength(150);

        builder.HasIndex(f => f.Fecha)
            .IsUnique();
    }
}
