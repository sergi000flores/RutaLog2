using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text;
using RutaLog.Core;

namespace RutaLog.WinForms;

internal sealed partial class VentanaPrincipal
{
    private readonly Label estadoBanco = Vista.Etiqueta("Cinco muestras por tamaño · semilla fija 43127 · valores normalizados por operación", 9, false, Vista.Secundario);
    private readonly ComboBox moduloBanco = Vista.Selector(["Ordenamiento", "Búsqueda"], 139, "Familia de algoritmos");
    private readonly ComboBox metricaBanco = Vista.Selector(["Tiempo de CPU", "Comparaciones"], 151, "Métrica de la gráfica");
    private readonly DataGridView mediciones = Vista.Tabla(("Algoritmo", 93), ("Registros", 79), ("Unidad", 72),
        ("CPU mediana (ms)", 113), ("CPU mín.–máx. (ms)", 147), ("Real (ms)", 89), ("Comparaciones", 112));
    private readonly GraficaBanco graficaBanco = new();
    private Button iniciarBanco = null!;
    private Button cancelarBanco = null!;
    private Button exportarBanco = null!;
    private CancellationTokenSource? cancelacionBanco;
    private Medicion[] resultados = [];

    private Control PrepararRendimiento()
    {
        var layout = Vista.Columna((SizeType.Absolute, 44), (SizeType.Absolute, 25), (SizeType.Percent, 54),
            (SizeType.Absolute, 28), (SizeType.Percent, 46));
        var acciones = Vista.Barra();
        iniciarBanco = Vista.BotonBase("Ejecutar banco", async (_, _) => await EjecutarBanco(), true);
        cancelarBanco = Vista.Boton("Cancelar", () => cancelacionBanco?.Cancel());
        exportarBanco = Vista.Boton("Exportar CSV", ExportarBanco);
        cancelarBanco.Enabled = false;
        exportarBanco.Enabled = false;
        acciones.Controls.AddRange([iniciarBanco, cancelarBanco, exportarBanco, moduloBanco, metricaBanco]);
        moduloBanco.SelectedIndexChanged += (_, _) => RefrescarBanco();
        metricaBanco.SelectedIndexChanged += (_, _) => RefrescarBanco();
        layout.Controls.Add(acciones, 0, 0);
        layout.Controls.Add(estadoBanco, 0, 1);
        layout.Controls.Add(graficaBanco, 0, 2);
        layout.Controls.Add(Vista.Etiqueta("Resultados por tamaño", 11, true), 0, 3);
        layout.Controls.Add(mediciones, 0, 4);
        return Vista.Tarjeta(layout);
    }

    private async Task EjecutarBanco()
    {
        if (cancelacionBanco is not null) return;
        using var cancelacion = new CancellationTokenSource();
        cancelacionBanco = cancelacion;
        iniciarBanco.Enabled = false;
        cancelarBanco.Enabled = true;
        estadoBanco.Text = "Preparando datos y calentando los algoritmos…";
        var progreso = new Progress<string>(texto => { if (!IsDisposed) estadoBanco.Text = texto; });
        try
        {
            var tabla = await Task.Run(() => BancoPruebas.Ejecutar(progreso, cancelacion.Token), cancelacion.Token);
            if (IsDisposed) return;
            resultados = tabla;
            exportarBanco.Enabled = true;
            estadoBanco.Text = "Banco completado · CPU del proceso · mediana y rango de cinco muestras";
            RefrescarBanco();
            Estado("Banco de rendimiento completado.");
        }
        catch (OperationCanceledException)
        {
            if (!IsDisposed) estadoBanco.Text = "Medición cancelada.";
        }
        catch (InvalidOperationException error)
        {
            if (!IsDisposed) Estado(error.Message, true);
        }
        finally
        {
            cancelacionBanco = null;
            if (!IsDisposed)
            {
                iniciarBanco.Enabled = true;
                cancelarBanco.Enabled = false;
            }
        }
    }

    private void RefrescarBanco()
    {
        string modulo = moduloBanco.SelectedIndex == 0 ? "Ordenamiento" : "Búsqueda";
        var filas = resultados.Where(x => x.Modulo == modulo).ToArray();
        mediciones.Rows.Clear();
        foreach (var fila in filas)
            Vista.Agregar(mediciones, fila, fila.Algoritmo, fila.Registros.ToString("N0"), fila.Unidad,
                Tiempo(fila.CpuMedianaMs), $"{Tiempo(fila.CpuMinMs)} – {Tiempo(fila.CpuMaxMs)}", Tiempo(fila.RealMedianaMs),
                fila.Comparaciones.ToString(fila.Unidad == "lote" ? "N0" : "N2"));
        graficaBanco.Actualizar(filas, metricaBanco.SelectedIndex == 0, moduloBanco.SelectedIndex == 1);
    }

    private static string Tiempo(double milisegundos) => milisegundos.ToString(milisegundos < .1 ? "0.000000" : "0.000");

    private void ExportarBanco() => Ejecutar(() =>
    {
        using var dialogo = new SaveFileDialog
        {
            Filter = "Archivo CSV|*.csv", FileName = "RutaLog-rendimiento.csv", AddExtension = true
        };
        if (dialogo.ShowDialog(this) != DialogResult.OK) return;
        File.WriteAllText(dialogo.FileName, BancoPruebas.ComoCsv(resultados), Encoding.UTF8);
        Estado($"Resultados guardados en {Path.GetFileName(dialogo.FileName)}.");
    });

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        cancelacionBanco?.Cancel();
        base.OnFormClosing(e);
    }
}

internal sealed class GraficaBanco : Control
{
    private Medicion[] filas = [];
    private bool cpu;
    private bool busqueda;
    private static readonly Color[] Colores = [Vista.Verde, Vista.Cafe, Vista.Secundario, Vista.CafeOscuro];

    public GraficaBanco()
    {
        Dock = DockStyle.Fill;
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Vista.Fondo;
        AccessibleName = "Gráfica comparativa del banco de rendimiento";
    }

    public void Actualizar(Medicion[] nuevas, bool mostrarCpu, bool esBusqueda)
    {
        filas = nuevas;
        cpu = mostrarCpu;
        busqueda = esBusqueda;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var texto = new SolidBrush(Vista.Secundario);
        using var letra = Vista.Fuente(8.5f);
        using var negrita = Vista.Fuente(9, FontStyle.Bold);
        if (filas.Length == 0 || Width < 300 || Height < 120)
        {
            const string mensaje = "Ejecuta el banco para ver la comparación.";
            SizeF medida = g.MeasureString(mensaje, negrita);
            g.DrawString(mensaje, negrita, texto, Math.Max(10, (Width - medida.Width) / 2), Math.Max(10, (Height - medida.Height) / 2));
            return;
        }

        var series = new List<(string Leyenda, (int N, double Valor, double Min, double Max)[] Puntos)>();
        foreach (var grupo in filas.GroupBy(f => f.Algoritmo))
            series.Add((grupo.Key, grupo.Select(f => (f.Registros, cpu ? f.CpuMedianaMs : f.Comparaciones,
                cpu ? f.CpuMinMs : f.Comparaciones, cpu ? f.CpuMaxMs : f.Comparaciones)).ToArray()));
        if (!cpu)
        {
            var modelo = filas.DistinctBy(f => f.Registros).ToArray();
            series.Add((busqueda ? "Modelo n" : "Modelo n log₂ n", modelo.Select(f => (f.Registros, f.Modelo, f.Modelo, f.Modelo)).ToArray()));
            if (busqueda) series.Add(("Modelo 1", modelo.Select(f => (f.Registros, 1d, 1d, 1d)).ToArray()));
        }
        bool logaritmica = busqueda;
        double Transformar(double valor) => logaritmica ? Math.Log10(Math.Max(valor, cpu ? .0000001 : .1)) : valor;
        var puntos = series.SelectMany(s => s.Puntos).ToArray();
        double minimo = logaritmica ? Math.Floor(puntos.Min(p => Transformar(p.Min))) : 0;
        double maximo = logaritmica ? Math.Ceiling(puntos.Max(p => Transformar(p.Max))) : puntos.Max(p => p.Max) * 1.10;
        if (maximo <= minimo) maximo = minimo + 1;
        float x0 = 74, x1 = Width - 37, y0 = 30, y1 = Height - 27;
        float X(int n) => x0 + 12 + (x1 - x0 - 12) * (n - 10_000) / 90_000f;
        float Y(double v) => y1 - (float)((Transformar(v) - minimo) / (maximo - minimo)) * (y1 - y0);
        using var guia = new Pen(Vista.Borde, 1);
        for (int i = 0; i <= 3; i++)
        {
            double valor = minimo + (maximo - minimo) * i / 3;
            double unidad = logaritmica ? Math.Pow(10, valor) : valor;
            float y = y1 - (y1 - y0) * i / 3;
            g.DrawLine(guia, x0, y, x1, y);
            g.DrawString(unidad.ToString(cpu ? "0.######" : "#,##0.##", CultureInfo.CurrentCulture), letra, texto, 7, y - 7);
        }
        foreach (int n in new[] { 10_000, 50_000, 100_000 })
            g.DrawString(n.ToString("N0"), letra, texto, X(n) - 20, y1 + 6);

        string unidadTexto = cpu ? (busqueda ? "CPU (ms/consulta)" : "CPU (ms/lote)") : "Comparaciones";
        if (logaritmica) unidadTexto += " · escala log";
        g.DrawString(unidadTexto, negrita, texto, 7, 7);
        float leyendaX = Math.Max(215, Width - series.Count * 103);
        for (int i = 0; i < series.Count; i++)
        {
            using var color = new SolidBrush(Colores[i]);
            using var linea = new Pen(Colores[i], 2.2f)
            {
                DashStyle = i switch { 2 => DashStyle.Dash, 3 => DashStyle.Dot, _ => DashStyle.Solid }
            };
            using var rango = new Pen(Color.FromArgb(135, Colores[i]), 1);
            var serie = series[i];
            g.FillEllipse(color, leyendaX, 11, 7, 7);
            g.DrawString(serie.Leyenda, letra, texto, leyendaX + 10, 7);
            leyendaX += g.MeasureString(serie.Leyenda, letra).Width + 22;
            var coordenadas = serie.Puntos.Select(p => new PointF(X(p.N), Y(p.Valor))).ToArray();
            if (coordenadas.Length > 1) g.DrawLines(linea, coordenadas);
            foreach (var p in serie.Puntos)
            {
                float x = X(p.N), y = Y(p.Valor);
                if (cpu && p.Max > p.Min)
                {
                    g.DrawLine(rango, x, Y(p.Min), x, Y(p.Max));
                    g.DrawLine(rango, x - 4, Y(p.Min), x + 4, Y(p.Min));
                    g.DrawLine(rango, x - 4, Y(p.Max), x + 4, Y(p.Max));
                }
                g.FillEllipse(color, x - 3, y - 3, 6, 6);
            }
        }
    }
}
