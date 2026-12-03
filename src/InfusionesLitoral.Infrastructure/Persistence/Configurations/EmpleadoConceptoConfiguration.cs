using InfusionesLitoral.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InfusionesLitoral.Infrastructure.Persistence.Configurations;

public class EmpleadoConceptoConfiguration : IEntityTypeConfiguration<EmpleadoConcepto>
{
    public void Configure(EntityTypeBuilder<EmpleadoConcepto> builder)
    {
        builder.ToTable("EmpleadoConceptos");

        builder.HasKey(ec => new { ec.EmpleadoId, ec.ConceptoSalarialId });

        builder.HasOne(ec => ec.Empleado)
            .WithMany(e => e.ConceptosAsignados)
            .HasForeignKey(ec => ec.EmpleadoId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(ec => ec.ConceptoSalarial)
            .WithMany()
            .HasForeignKey(ec => ec.ConceptoSalarialId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
