namespace InfusionesLitoral.Tests.Architecture;

public class CleanArchitectureTests
{
    [Fact]
    public void Domain_NoDebeDependerDeCapasExternasNiLibreriasDeInfraestructura()
    {
        var refs = typeof(InfusionesLitoral.Domain.AssemblyMarker).Assembly
            .GetReferencedAssemblies().Select(a => a.Name!).ToList();

        Assert.DoesNotContain(refs, r => r.StartsWith("InfusionesLitoral.Application"));
        Assert.DoesNotContain(refs, r => r.StartsWith("InfusionesLitoral.Infrastructure"));
        Assert.DoesNotContain(refs, r => r.StartsWith("InfusionesLitoral.WinForms"));
        Assert.DoesNotContain(refs, r => r.StartsWith("Microsoft.EntityFrameworkCore"));
        Assert.DoesNotContain(refs, r => r.StartsWith("ClosedXML"));
        Assert.DoesNotContain(refs, r => r.StartsWith("System.Windows.Forms"));
    }

    [Fact]
    public void Application_NoDebeDependerDeInfraestructuraNiWinForms()
    {
        var refs = typeof(InfusionesLitoral.Application.AssemblyMarker).Assembly
            .GetReferencedAssemblies().Select(a => a.Name!).ToList();

        Assert.DoesNotContain(refs, r => r.StartsWith("InfusionesLitoral.Infrastructure"));
        Assert.DoesNotContain(refs, r => r.StartsWith("InfusionesLitoral.WinForms"));
        Assert.DoesNotContain(refs, r => r.StartsWith("Microsoft.EntityFrameworkCore"));
        Assert.DoesNotContain(refs, r => r.StartsWith("ClosedXML"));
        Assert.DoesNotContain(refs, r => r.StartsWith("System.Windows.Forms"));
    }
}
