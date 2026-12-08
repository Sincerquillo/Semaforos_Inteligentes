using Semaforos_Inteligentes.Web.Services.Rendimiento;

namespace Semaforos_Inteligentes.Tests;

// Fase 7C: geometría y textos de las gráficas de Rendimiento.
public class GraficasTests
{
    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(0.4, 0.4, 0.1)]
    [InlineData(8.3, 10, 5)]
    [InlineData(27, 30, 10)]
    [InlineData(30, 30, 10)]
    [InlineData(50, 60, 20)]
    [InlineData(100, 100, 50)]
    public void ElEjeUsaMarcasRedondasYLlegaAlMaximo(double maximo, double tope, double paso)
    {
        var escala = Graficas.Escala(maximo);

        Assert.Equal(tope, escala.Tope, 6);
        Assert.Equal(paso, escala.Paso, 6);
        Assert.True(escala.Tope >= maximo);
    }

    [Fact]
    public void ConPocasActivacionesCadaValorEsSuClaseYUsaLosPasosMasOscuros()
    {
        var limites = Graficas.LimitesCalor(3);

        Assert.Equal([1, 2, 3], limites);
        Assert.Equal(0, Graficas.ClaseCalor(0, limites));
        Assert.Equal(3, Graficas.ClaseCalor(1, limites));
        Assert.Equal(5, Graficas.ClaseCalor(3, limites));
    }

    [Fact]
    public void ConMuchasActivacionesHayCincoClasesDeIgualAncho()
    {
        var limites = Graficas.LimitesCalor(50);

        Assert.Equal([10, 20, 30, 40, 50], limites);
        Assert.Equal(1, Graficas.ClaseCalor(1, limites));
        Assert.Equal(1, Graficas.ClaseCalor(10, limites));
        Assert.Equal(2, Graficas.ClaseCalor(11, limites));
        Assert.Equal(5, Graficas.ClaseCalor(50, limites));
        Assert.Empty(Graficas.LimitesCalor(0));
    }

    [Fact]
    public void LasBarrasTienenElExtremoRedondeadoYLaBaseRecta()
    {
        // Horizontal: empieza recta en x = 10 y termina redondeada (curva Q) en x = 110.
        string barra = Graficas.BarraHorizontal(10, 20, 100, 12);
        Assert.StartsWith("M10,20 H106 Q110,20 110,24", barra);
        Assert.EndsWith("H10 Z", barra);

        // Columna: crece desde la base (y = 200) y se redondea arriba (y = 150).
        string columna = Graficas.Columna(40, 200, 22, 50);
        Assert.StartsWith("M40,200 V154 Q40,150 44,150", columna);
        Assert.EndsWith("V200 Z", columna);

        // Una barra muy corta no dibuja un radio mayor que su largo.
        Assert.StartsWith("M0,0 H0 Q1,0 1,1", Graficas.BarraHorizontal(0, 0, 1, 12));
    }

    [Fact]
    public void LosTextosUsanElFormatoDeRepublicaDominicana()
    {
        Assert.Equal("8.3 s", Graficas.Segundos(8.25));
        Assert.Equal("12 s", Graficas.Segundos(12.4));
        Assert.Equal("sin datos", Graficas.Segundos(null));
        Assert.Equal("1,234", Graficas.Entero(1234));
        Assert.Equal("33 %", Graficas.Porcentaje(1, 3));
        Assert.Equal("0 %", Graficas.Porcentaje(0, 0));
    }
}
