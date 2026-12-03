using InfusionesLitoral.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InfusionesLitoral.Infrastructure.Persistence.Configurations;

public class ConceptoSalarialConfiguration : IEntityTypeConfiguration<ConceptoSalarial>
{
    public void Configure(EntityTypeBuilder<ConceptoSalarial> builder)
    {
        builder.ToTable("ConceptosSalariales");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Nombre)
            .IsRequired()
            .HasMaxLength(120);

        builder.Property(c => c.Tipo)
            .IsRequired();

        builder.Property(c => c.TipoCalculo)
            .IsRequired();

        builder.Property(c => c.Valor)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(c => c.EsGlobal)
            .IsRequired();

        builder.Property(c => c.Activo)
            .IsRequired();

        builder.HasIndex(c => c.Nombre)
            .IsUnique();
    }
}
