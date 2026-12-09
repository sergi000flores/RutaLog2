namespace RutaLog.Core;

public sealed record NodoLogistico(string Nombre, string Tipo, float X, float Y, bool Aislado = false);
public sealed record Tramo(int A, int B, int Km, bool Activo = true);
public sealed record PasoRuta(int Nodo, long Distancia, int Predecesor, string Relajaciones);
public sealed record ResultadoRuta(long? Distancia, int[] Camino, PasoRuta[] Traza);
internal sealed record EstadoRed(NodoLogistico[] Nodos, Tramo[] Tramos);

/// <summary>Grafo no dirigido. Las dos referencias de adyacencia comparten el mismo identificador de tramo.</summary>
public sealed class RedLogistica
{
    private sealed record Arista(int Destino, int Tramo, Arista? Siguiente);
    private readonly List<NodoLogistico> nodos;
    private readonly List<Arista?> adyacencia;
    private readonly List<Tramo> tramos = [];
    private readonly ArchivoJson<EstadoRed>? archivo;

    public RedLogistica(IEnumerable<NodoLogistico> nodos)
    {
        this.nodos = nodos.ToList();
        adyacencia = new List<Arista?>(new Arista?[this.nodos.Count]);
        Nodos = this.nodos.AsReadOnly();
        Tramos = tramos.AsReadOnly();
    }

    private RedLogistica(EstadoRed estado, ArchivoJson<EstadoRed>? archivo = null) : this(estado.Nodos)
    {
        foreach (var tramo in estado.Tramos) AgregarTramo(tramo);
        this.archivo = archivo;
    }

    public IReadOnlyList<NodoLogistico> Nodos { get; }
    public IReadOnlyList<Tramo> Tramos { get; }

    public int AgregarNodo(NodoLogistico nodo)
    {
        string nombre = nodo.Nombre.Trim();
        if (nombre.Length is < 1 or > 50) throw new ArgumentException("Escribe un nombre de 1 a 50 caracteres.");
        if (nodos.Any(n => string.Equals(n.Nombre, nombre, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Ya existe un vértice con ese nombre.");
        if (!(nodo.X >= 0 && nodo.X <= 1 && nodo.Y >= 0 && nodo.Y <= 1))
            throw new ArgumentException("La posición del vértice está fuera del mapa.");
        nodo = nodo with { Nombre = nombre };
        // Los envíos guardan el índice del vértice. Las altas se agregan al final.
        archivo?.Guardar(new EstadoRed(nodos.Append(nodo).ToArray(), tramos.ToArray()));
        nodos.Add(nodo);
        adyacencia.Add(null);
        return nodos.Count - 1;
    }

    public void CambiarAislamiento(int id, bool aislado)
    {
        ValidarNodo(id);
        if (nodos[id].Aislado == aislado) return;
        var nodo = nodos[id] with { Aislado = aislado };
        archivo?.Guardar(new EstadoRed(nodos.Select((actual, i) => i == id ? nodo : actual).ToArray(), tramos.ToArray()));
        nodos[id] = nodo;
    }

    public bool TieneExtremoAislado(Tramo tramo) => nodos[tramo.A].Aislado || nodos[tramo.B].Aislado;

    public bool EsTransitable(Tramo tramo) => tramo.Activo && !TieneExtremoAislado(tramo);

    public void AgregarTramo(int a, int b, int km) => AgregarTramo(new Tramo(a, b, km));

    private void AgregarTramo(Tramo tramo)
    {
        var (a, b, km, _) = tramo;
        ValidarNodo(a);
        ValidarNodo(b);
        if (a == b || km < 0) throw new ArgumentException("Une nodos distintos con un peso no negativo.");
        for (var arista = adyacencia[a]; arista != null; arista = arista.Siguiente)
            if (arista.Destino == b) throw new ArgumentException("El tramo ya existe.");
        archivo?.Guardar(new EstadoRed(nodos.ToArray(), tramos.Append(tramo).ToArray()));
        int id = tramos.Count;
        tramos.Add(tramo);
        adyacencia[a] = new Arista(b, id, adyacencia[a]);
        adyacencia[b] = new Arista(a, id, adyacencia[b]);
    }

    public void ActualizarTramo(int id, int km, bool activo)
    {
        if (km < 0) throw new ArgumentOutOfRangeException(nameof(km), "Dijkstra requiere un peso no negativo.");
        var tramo = tramos[id] with { Km = km, Activo = activo };
        if (tramo == tramos[id]) return;
        archivo?.Guardar(new EstadoRed(nodos.ToArray(), tramos.Select((actual, i) => i == id ? tramo : actual).ToArray()));
        tramos[id] = tramo;
    }

    internal long MedirCamino(IReadOnlyList<int> camino)
    {
        long total = 0;
        for (int i = 1; i < camino.Count; i++)
        {
            int destino = camino[i];
            var arista = adyacencia[camino[i - 1]];
            while (arista is not null && arista.Destino != destino) arista = arista.Siguiente;
            if (arista is null) throw new InvalidOperationException("El recorrido contiene puntos sin conexión.");
            total += tramos[arista.Tramo].Km;
        }
        return total;
    }

    public ResultadoRuta Dijkstra(int origen, int destino, bool capturarTraza = true)
    {
        ValidarNodo(origen);
        ValidarNodo(destino);
        var distancia = new long[nodos.Count];
        var cantidadTramos = new int[nodos.Count];
        var previo = new int[nodos.Count];
        Array.Fill(distancia, long.MaxValue);
        Array.Fill(cantidadTramos, int.MaxValue);
        Array.Fill(previo, -1);

        // Una referencia por vértice permite decrease-key sin duplicar candidatos.
        var frontera = new Monticulo<(long Costo, int Tramos, int Nodo)>((a, b) => a.CompareTo(b));
        var referencias = new Monticulo<(long, int, int)>.Referencia?[nodos.Count];
        var pasos = capturarTraza ? new List<PasoRuta>() : null;
        distancia[origen] = 0;
        cantidadTramos[origen] = 0;
        referencias[origen] = frontera.Agregar((0, 0, origen));
        while (frontera.IntentarExtraer(out var extremo))
        {
            var (costo, recorridos, actual) = extremo;
            referencias[actual] = null;
            var cambios = pasos is null ? null : new List<string>();
            if (actual != destino)
            {
                for (var arista = adyacencia[actual]; arista != null; arista = arista.Siguiente)
                {
                    Tramo tramo = tramos[arista.Tramo];
                    int vecino = arista.Destino;
                    long candidato = costo + tramo.Km;
                    int tramosCandidato = recorridos + 1;
                    if (!EsTransitable(tramo) || (candidato, tramosCandidato).CompareTo((distancia[vecino], cantidadTramos[vecino])) >= 0)
                        continue;
                    long anterior = distancia[vecino];
                    distancia[vecino] = candidato;
                    cantidadTramos[vecino] = tramosCandidato;
                    previo[vecino] = actual;
                    if (referencias[vecino] is { } referencia)
                        frontera.Actualizar(referencia, (candidato, tramosCandidato, vecino));
                    else
                        referencias[vecino] = frontera.Agregar((candidato, tramosCandidato, vecino));
                    cambios?.Add(candidato == anterior
                        ? $"{nodos[vecino].Nombre} {candidato} km con {tramosCandidato} tramos"
                        : $"{nodos[vecino].Nombre} {(anterior == long.MaxValue ? "∞" : anterior)} → {candidato}");
                }
            }
            if (pasos is not null)
                pasos.Add(new PasoRuta(actual, costo, previo[actual], string.Join(" · ", cambios!)));
            if (actual == destino)
                return new ResultadoRuta(costo, Reconstruir(previo, destino), pasos?.ToArray() ?? []);
        }
        return new ResultadoRuta(null, [], pasos?.ToArray() ?? []);
    }

    private static int[] Reconstruir(int[] previo, int destino)
    {
        int longitud = 0;
        for (int cursor = destino; cursor >= 0; cursor = previo[cursor]) longitud++;
        var camino = new int[longitud];
        EscribirCamino(previo, camino, 0, longitud, ref destino);
        return camino;
    }

    // Se recorre la cadena de atrás hacia delante. Dividir el intervalo limita la pila de llamadas a O(log k).
    private static void EscribirCamino(int[] previo, int[] camino, int inicio, int longitud, ref int cursor)
    {
        if (longitud == 1)
        {
            camino[inicio] = cursor;
            cursor = previo[cursor];
            return;
        }
        int izquierda = longitud / 2;
        EscribirCamino(previo, camino, inicio + izquierda, longitud - izquierda, ref cursor);
        EscribirCamino(previo, camino, inicio, izquierda, ref cursor);
    }

    private void ValidarNodo(int id)
    {
        if ((uint)id >= (uint)nodos.Count) throw new ArgumentOutOfRangeException(nameof(id));
    }

    public static RedLogistica Abrir(string ruta)
    {
        var archivo = new ArchivoJson<EstadoRed>(ruta, "El archivo de la red está vacío.");
        var estado = archivo.Leer() ?? CrearEstadoDemo();
        if (estado.Nodos is not { Length: >= 9 } || estado.Tramos is null ||
            estado.Nodos.Any(n => n is null || string.IsNullOrWhiteSpace(n.Nombre) ||
                n.X is < 0 or > 1 || n.Y is < 0 or > 1) || estado.Tramos.Any(t => t is null))
            throw new InvalidDataException("El archivo de la red contiene vértices o tramos inválidos.");
        return new RedLogistica(estado, archivo);
    }

    public static RedLogistica CrearDemo() => new(CrearEstadoDemo());

    private static EstadoRed CrearEstadoDemo() => new(
        [
            new("Almacén central", "Almacén", .12f, .48f),
        new("Hub Norte", "Acopio", .34f, .18f),
        new("Hub Oriente", "Acopio", .38f, .47f),
        new("Hub Sur", "Acopio", .33f, .79f),
        new("Hub Centro", "Acopio", .59f, .25f),
        new("Zona industrial", "Acopio", .63f, .63f),
        new("Punto Río", "Entrega", .86f, .20f),
        new("Punto Parque", "Entrega", .85f, .73f),
            new("Punto Sierra", "Entrega", .94f, .45f)
        ],
        [
            new(0, 1, 4), new(0, 2, 6), new(0, 3, 7), new(1, 2, 4), new(1, 4, 3),
            new(2, 5, 2), new(3, 4, 2), new(3, 5, 4), new(4, 5, 6), new(4, 6, 4),
            new(5, 6, 5), new(5, 7, 3), new(6, 7, 8), new(6, 8, 3), new(7, 8, 4)
        ]);
}
