using InfusionesLitoral.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InfusionesLitoral.Infrastructure.Persistence.Configurations;

public class LiquidacionDetalleConfiguration : IEntityTypeConfiguration<LiquidacionDetalle>
{
    public void Configure(EntityTypeBuilder<LiquidacionDetalle> builder)
    {
        builder.ToTable("LiquidacionDetalles");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.LiquidacionId)
            .IsRequired();

        builder.Property(d => d.Descripcion)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(d => d.Categoria)
            .IsRequired();

        builder.Property(d => d.Cantidad)
            .HasPrecision(10, 2);

        builder.Property(d => d.ValorUnitario)
            .HasPrecision(18, 2);

        builder.Property(d => d.Importe)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.HasOne<ConceptoSalarial>()
            .WithMany()
            .HasForeignKey(d => d.ConceptoSalarialId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
