using System.Diagnostics;
using System.Globalization;

namespace RutaLog.Core;

public sealed record Medicion(
    string Modulo, string Algoritmo, int Registros, string Unidad,
    int OperacionesPorMuestra, double CpuMedianaMs, double CpuMinMs, double CpuMaxMs,
    double RealMedianaMs, double Comparaciones, double Modelo);

public static class BancoPruebas
{
    public const int Semilla = 43127;
    public const int Muestras = 5;
    private const int Consultas = 128;
    private readonly record struct PaquetePrueba(int PesoGramos, int CP, bool Express, int Turno);
    private readonly record struct Tiempo(double Cpu, double Real);
    private static readonly Comparison<PaquetePrueba> PorPeso = (a, b) =>
    {
        int peso = a.PesoGramos.CompareTo(b.PesoGramos);
        return peso != 0 ? peso : a.Turno.CompareTo(b.Turno);
    };

    public static Medicion[] Ejecutar(IProgress<string>? progreso = null, CancellationToken cancelacion = default)
    {
        using var proceso = Process.GetCurrentProcess();
        var resultados = new List<Medicion>();
        // Calentamiento fuera de las muestras.
        _ = MedirTamano(1_000, 2, 1, proceso, cancelacion);
        foreach (int n in new[] { 10_000, 50_000, 100_000 })
        {
            cancelacion.ThrowIfCancellationRequested();
            progreso?.Report($"Midiendo {n:N0} registros…");
            int lotes = Math.Clamp(720_000 / n, 12, 64);
            resultados.AddRange(MedirTamano(n, lotes, Muestras, proceso, cancelacion));
        }
        return resultados.ToArray();
    }

    private static Medicion[] MedirTamano(int n, int lotes, int muestras, Process proceso, CancellationToken token)
    {
        var random = new Random(Semilla + n);
        var paquetes = new PaquetePrueba[n];
        var guias = new string[n];
        var indice = new TablaHash<int>();
        for (int i = 0; i < n; i++)
        {
            paquetes[i] = new PaquetePrueba(random.Next(1, 1_200_001), random.Next(100_000), random.Next(2) == 1, i);
            guias[i] = $"RL-{i:D6}";
            indice.Agregar(guias[i], i);
        }

        var consultas = new string[Consultas];
        for (int i = 0; i < Consultas; i++)
        {
            int posicion = i % 2 == 0 ? random.Next(n) : n + random.Next(n);
            consultas[i] = $"RL-{posicion:D6}";
        }
        long comparacionesLineales = 0;
        long comparacionesHash = 0;
        foreach (string consulta in consultas)
        {
            int posicion = BuscarSecuencial(guias, consulta);
            comparacionesLineales += posicion < 0 ? guias.Length : posicion + 1;
            var traza = indice.Trazar(consulta);
            if (traza.Encontrada != (posicion >= 0)) throw new InvalidOperationException("Búsquedas inconsistentes.");
            comparacionesHash += traza.Visitadas.Length;
        }

        int repeticionesHash = n < 10_000 ? 128 : 32_768;
        int repeticionesLineales = n < 10_000 ? 2 : Math.Clamp(200_000 / n, 2, 20);
        var quick = new Tiempo[muestras];
        var merge = new Tiempo[muestras];
        var hash = new Tiempo[muestras];
        var secuencial = new Tiempo[muestras];
        for (int i = 0; i < muestras; i++)
        {
            token.ThrowIfCancellationRequested();
            if (i % 2 == 0)
            {
                quick[i] = MedirOrden(paquetes, lotes, Ordenacion.QuickSort, proceso, token);
                merge[i] = MedirOrden(paquetes, lotes, Ordenacion.MergeSort, proceso, token);
                hash[i] = MedirBusqueda(consultas, repeticionesHash, q => indice.Buscar(q, out _), proceso, token);
                secuencial[i] = MedirBusqueda(consultas, repeticionesLineales, q => BuscarSecuencial(guias, q) >= 0, proceso, token);
            }
            else
            {
                merge[i] = MedirOrden(paquetes, lotes, Ordenacion.MergeSort, proceso, token);
                quick[i] = MedirOrden(paquetes, lotes, Ordenacion.QuickSort, proceso, token);
                secuencial[i] = MedirBusqueda(consultas, repeticionesLineales, q => BuscarSecuencial(guias, q) >= 0, proceso, token);
                hash[i] = MedirBusqueda(consultas, repeticionesHash, q => indice.Buscar(q, out _), proceso, token);
            }
        }
        double modeloOrden = n * Math.Log2(n);
        return [
            Resumir("Ordenamiento", "QuickSort", n, "lote", lotes, quick, Contar(paquetes, Ordenacion.QuickSort), modeloOrden),
            Resumir("Ordenamiento", "MergeSort", n, "lote", lotes, merge, Contar(paquetes, Ordenacion.MergeSort), modeloOrden),
            Resumir("Búsqueda", "Hash", n, "consulta", Consultas * repeticionesHash, hash, (double)comparacionesHash / Consultas, 1),
            Resumir("Búsqueda", "Secuencial", n, "consulta", Consultas * repeticionesLineales, secuencial, (double)comparacionesLineales / Consultas, n)
        ];
    }

    private static int BuscarSecuencial(string[] guias, string consulta)
    {
        for (int i = 0; i < guias.Length; i++)
            if (string.Equals(guias[i], consulta, StringComparison.Ordinal)) return i;
        return -1;
    }

    private static Tiempo MedirOrden(PaquetePrueba[] original, int lotes,
        Action<PaquetePrueba[], Comparison<PaquetePrueba>> algoritmo, Process proceso, CancellationToken token)
    {
        var copias = new PaquetePrueba[lotes][];
        for (int i = 0; i < copias.Length; i++) copias[i] = (PaquetePrueba[])original.Clone();
        var tiempo = Cronometrar(proceso, lotes, () =>
        {
            foreach (var copia in copias)
            {
                token.ThrowIfCancellationRequested();
                algoritmo(copia, PorPeso);
            }
        });
        foreach (var copia in copias)
            for (int i = 1; i < copia.Length; i++)
                if (PorPeso(copia[i - 1], copia[i]) > 0) throw new InvalidOperationException("Lote fuera de orden.");
        return tiempo;
    }

    private static Tiempo MedirBusqueda(string[] consultas, int repeticiones, Func<string, bool> buscar,
        Process proceso, CancellationToken token)
    {
        int aciertos = 0;
        var tiempo = Cronometrar(proceso, consultas.Length * repeticiones, () =>
        {
            for (int i = 0; i < repeticiones; i++)
            {
                token.ThrowIfCancellationRequested();
                foreach (string consulta in consultas)
                    if (buscar(consulta)) aciertos++;
            }
        });
        if (aciertos != consultas.Length / 2 * repeticiones) throw new InvalidOperationException("Conteo de aciertos incorrecto.");
        return tiempo;
    }

    private static Tiempo Cronometrar(Process proceso, int operaciones, Action ejecutar)
    {
        TimeSpan inicioCpu = proceso.TotalProcessorTime;
        long inicioReal = Stopwatch.GetTimestamp();
        ejecutar();
        TimeSpan real = Stopwatch.GetElapsedTime(inicioReal);
        TimeSpan cpu = proceso.TotalProcessorTime - inicioCpu;
        return new Tiempo(cpu.TotalMilliseconds / operaciones, real.TotalMilliseconds / operaciones);
    }

    private static long Contar(PaquetePrueba[] original, Action<PaquetePrueba[], Comparison<PaquetePrueba>> algoritmo)
    {
        long comparaciones = 0;
        algoritmo((PaquetePrueba[])original.Clone(), (a, b) =>
        {
            comparaciones++;
            return PorPeso(a, b);
        });
        return comparaciones;
    }

    private static Medicion Resumir(string modulo, string algoritmo, int n, string unidad, int operaciones,
        Tiempo[] tiempos, double comparaciones, double modelo)
    {
        var cpu = tiempos.Select(t => t.Cpu).Order().ToArray();
        var real = tiempos.Select(t => t.Real).Order().ToArray();
        return new Medicion(modulo, algoritmo, n, unidad, operaciones, cpu[cpu.Length / 2], cpu[0], cpu[^1],
            real[real.Length / 2], comparaciones, modelo);
    }

    public static string ComoCsv(IEnumerable<Medicion> filas)
    {
        var lineas = filas.Select(x => FormattableString.Invariant(
            $"{x.Modulo},{x.Algoritmo},{x.Registros},{x.Unidad},{Muestras},{x.OperacionesPorMuestra},{x.CpuMedianaMs:F9},{x.CpuMinMs:F9},{x.CpuMaxMs:F9},{x.RealMedianaMs:F9},{x.Comparaciones:F4},{x.Modelo:F4}"));
        return "modulo,algoritmo,n,unidad,muestras,operaciones_por_muestra,cpu_mediana_ms,cpu_min_ms,cpu_max_ms,real_mediana_ms,comparaciones_por_unidad,modelo_asintotico\n"
            + string.Join("\n", lineas) + "\n";
    }
}
