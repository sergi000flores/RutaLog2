using System.Text.RegularExpressions;

namespace RutaLog.Core;

public enum Urgencia { Estandar, Express }
public enum EstadoEnvio { EnAlmacen, EnTransito, Entregado }

public sealed record Cliente(string Nombre);
public sealed record Pedido(string CodigoPostal, int Origen, int Destino, Urgencia Urgencia);
public sealed record DatosEnvio(string Guia, Cliente Cliente, Pedido Pedido, decimal Peso);
public sealed record Envio(DatosEnvio Datos, long Turno, EstadoEnvio Estado = EstadoEnvio.EnAlmacen, string? Unidad = null)
{
    public string Guia => Datos.Guia;
}
public sealed record Vehiculo(string Id, string Nombre, decimal Capacidad);
public sealed record CargaVehicular(Vehiculo Vehiculo, decimal Carga, int Nodo = 0, IReadOnlyList<int>? Camino = null)
{
    public bool Disponible => Camino is null && Carga == 0;
    public int? SiguienteParada { get; init; }
    public int? UltimaEntrega { get; init; }
}
public sealed record PosicionUnidad(int Nodo, int[]? Camino = null);
public sealed record MovimientoUnidad(string Unidad, PosicionUnidad Antes, PosicionUnidad Despues);
public sealed record LoteEnvios(Envio[] Antes, Envio[] Despues);
public sealed record Cambio(string Accion, Envio? Antes, Envio? Despues, MovimientoUnidad? Movimiento = null, LoteEnvios? Lote = null)
{
    public string Guia => (Despues ?? Antes)?.Guia ?? Movimiento!.Unidad;
}
public sealed record Evento(DateTimeOffset Hora, string Accion, string Guia, string Estado);
public sealed record Instantanea(long SiguienteTurno, Envio[] Envios, Cambio[] PendientesDeDeshacer, Evento[] Bitacora,
    PosicionUnidad[]? Posiciones = null);

public interface IAlmacenEstado
{
    Instantanea? Leer();
    void Guardar(Instantanea estado);
}

public sealed class ArchivoAlmacen(string ruta) : IAlmacenEstado
{
    private readonly ArchivoJson<Instantanea> archivo = new(ruta, "El archivo del almacén está vacío.");
    public Instantanea? Leer() => archivo.Leer();
    public void Guardar(Instantanea estado) => archivo.Guardar(estado);
}

/// <summary>Coordina los índices, la flota y la pila. Los cambios representan imágenes anterior y posterior.</summary>
public sealed partial class Almacen
{
    private sealed class Entrada(Envio envio)
    {
        public Envio Envio { get; } = envio;
        public Monticulo<Envio>.Referencia? EnCola { get; set; }
    }

    private static readonly Vehiculo[] Flota =
    [
        new("VH-01", "Van urbana", 120), new("VH-02", "Furgón regional", 350), new("VH-03", "Camión de carga", 1_200)
    ];

    private readonly TablaHash<Entrada> catalogo = new();
    private readonly Monticulo<Envio> cola = new(CompararTurno);
    private readonly Pila<Cambio> deshacer = new();
    private readonly List<Evento> bitacora = [];
    private readonly decimal[] cargas = new decimal[Flota.Length];
    private readonly PosicionUnidad[] posiciones = Flota.Select(_ => new PosicionUnidad(0)).ToArray();
    private readonly IAlmacenEstado? archivo;
    private readonly Func<int> contarNodos;
    private long siguienteTurno = 1;

    public Almacen(int cantidadNodos, IAlmacenEstado? archivo = null, bool incluirDemo = false)
        : this(() => cantidadNodos, archivo, incluirDemo) { }

    public Almacen(RedLogistica red, IAlmacenEstado? archivo = null, bool incluirDemo = false)
        : this(() => red.Nodos.Count, archivo, incluirDemo) { }

    private Almacen(Func<int> contarNodos, IAlmacenEstado? archivo, bool incluirDemo)
    {
        if (contarNodos() <= 0) throw new ArgumentOutOfRangeException("cantidadNodos");
        this.contarNodos = contarNodos;
        this.archivo = archivo;
        var estado = archivo?.Leer();
        if (estado is not null) Cargar(estado);
        else if (incluirDemo) CargarDemo();
    }

    public int Pendientes => cola.Count;
    public int Count => catalogo.Count;
    public int CapacidadIndice => catalogo.Capacidad;
    public double FactorCarga => catalogo.Carga;
    public string? UltimaAccion => deshacer.IntentarVer(out var cambio) ? $"{cambio.Accion} · {cambio.Guia}" : null;
    public Envio? Proximo => cola.IntentarVer(out var envio) ? envio : null;
    public IEnumerable<Envio> Envios => catalogo.Valores().Select(entrada => entrada.Envio);
    public IEnumerable<Evento> Eventos => bitacora.AsEnumerable().Reverse();
    public IEnumerable<CargaVehicular> Vehiculos => Flota.Select((vehiculo, i) =>
    {
        var posicion = posiciones[i];
        var paradas = ParadasPendientes(i);
        return new CargaVehicular(vehiculo, cargas[i], posicion.Nodo,
            posicion.Camino is { } camino ? Array.AsReadOnly(camino) : null)
        {
            SiguienteParada = paradas.Where(n => n != posicion.Nodo).Select(n => (int?)n).FirstOrDefault(),
            UltimaEntrega = paradas.Length > 0 ? paradas[^1] : null
        };
    });

    [GeneratedRegex("^[A-Z0-9-]{3,24}$", RegexOptions.CultureInvariant)]
    private static partial Regex FormatoGuia();
    [GeneratedRegex("^[0-9]{5}$", RegexOptions.CultureInvariant)]
    private static partial Regex FormatoCodigoPostal();

    public static string NormalizarGuia(string guia) => guia.Trim().ToUpperInvariant();
    public Envio? Buscar(string guia) => catalogo.Buscar(NormalizarGuia(guia), out var entrada) ? entrada.Envio : null;
    public (uint Hash, int Cubeta, string[] Visitadas, bool Encontrada) Trazar(string guia) =>
        catalogo.Trazar(NormalizarGuia(guia));

    public void Registrar(DatosEnvio datos)
    {
        datos = Validar(datos);
        if (catalogo.Buscar(datos.Guia, out _)) throw new InvalidOperationException("La guía ya está registrada.");
        long turno = siguienteTurno;
        siguienteTurno = checked(turno + 1);
        try { Confirmar(new Cambio("Registro", null, new Envio(datos, turno))); }
        catch { siguienteTurno = turno; throw; }
    }

    public void Editar(string guia, DatosEnvio datos)
    {
        Envio anterior = ExigirEstado(guia, EstadoEnvio.EnAlmacen);
        datos = Validar(datos with { Guia = anterior.Guia });
        if (datos != anterior.Datos) Confirmar(new Cambio("Edición", anterior, anterior with { Datos = datos }));
    }

    public void Eliminar(string guia)
    {
        Envio anterior = ExigirEstado(guia, EstadoEnvio.EnAlmacen);
        Confirmar(new Cambio("Baja", anterior, null));
    }

    public Envio Despachar(string unidad) =>
        Despachar(unidad, Proximo ?? throw new InvalidOperationException("La cola de despacho está vacía."));

    public Envio Despachar(string unidad, string guia) =>
        Despachar(unidad, ExigirEstado(guia, EstadoEnvio.EnAlmacen));

    private Envio Despachar(string unidad, Envio anterior)
    {
        int i = IndiceUnidad(unidad);
        if (posiciones[i].Camino is not null) throw new InvalidOperationException("La unidad ya tiene un viaje activo.");
        decimal libre = Flota[i].Capacidad - cargas[i];
        if (anterior.Datos.Peso > libre)
            throw new InvalidOperationException($"La guía {anterior.Guia} pesa {anterior.Datos.Peso:0.##} kg. La unidad tiene {libre:0.##} kg libres.");
        var enviado = anterior with { Estado = EstadoEnvio.EnTransito, Unidad = unidad };
        var movimiento = cargas[i] == 0 ? new MovimientoUnidad(unidad, posiciones[i], new PosicionUnidad(anterior.Datos.Pedido.Origen)) : null;
        Confirmar(new Cambio("Despacho", anterior, enviado, movimiento));
        return enviado;
    }

    public void Entregar(string guia)
    {
        Envio anterior = ExigirEstado(guia, EstadoEnvio.EnTransito);
        string unidad = anterior.Unidad!;
        int i = IndiceUnidad(unidad);
        var posicion = posiciones[i];
        int destino = anterior.Datos.Pedido.Destino;
        if (posicion.Camino is not null && posicion.Nodo != destino)
            throw new InvalidOperationException("Confirma la llegada al destino de esta guía antes de entregarla.");
        bool fin = cargas[i] == anterior.Datos.Peso;
        var movimiento = fin ? new MovimientoUnidad(unidad, posicion, new PosicionUnidad(destino)) : null;
        Confirmar(new Cambio("Entrega", anterior, anterior with { Estado = EstadoEnvio.Entregado }, movimiento));
    }

    public bool Deshacer()
    {
        if (!deshacer.IntentarVer(out var cambio)) return false;
        Aplicar(cambio, inverso: true);
        deshacer.IntentarDesapilar(out _);
        bitacora.Add(NuevoEvento(cambio, inverso: true));
        try { Guardar(); }
        catch
        {
            bitacora.RemoveAt(bitacora.Count - 1);
            deshacer.Apilar(cambio);
            Aplicar(cambio);
            throw;
        }
        return true;
    }

    public static int CompararTurno(Envio a, Envio b)
    {
        int urgencia = b.Datos.Pedido.Urgencia.CompareTo(a.Datos.Pedido.Urgencia);
        return urgencia != 0 ? urgencia : a.Turno.CompareTo(b.Turno);
    }

    private void Confirmar(Cambio cambio)
    {
        Aplicar(cambio);
        deshacer.Apilar(cambio);
        bitacora.Add(NuevoEvento(cambio));
        try { Guardar(); }
        catch
        {
            bitacora.RemoveAt(bitacora.Count - 1);
            deshacer.IntentarDesapilar(out _);
            Aplicar(cambio, inverso: true);
            throw;
        }
    }

    private void Aplicar(Cambio cambio, bool inverso = false)
    {
        Aplicar(inverso ? cambio.Despues : cambio.Antes, inverso ? cambio.Antes : cambio.Despues);
        if (cambio.Lote is { } lote)
            for (int i = 0; i < lote.Antes.Length; i++)
                Aplicar(inverso ? lote.Despues[i] : lote.Antes[i], inverso ? lote.Antes[i] : lote.Despues[i]);
        if (cambio.Movimiento is { } movimiento)
        {
            int i = IndiceUnidad(movimiento.Unidad);
            var posicion = inverso ? movimiento.Antes : movimiento.Despues;
            posiciones[i] = cargas[i] == 0 ? new PosicionUnidad(posicion.Nodo) : posicion;
        }
    }

    private void Aplicar(Envio? antes, Envio? despues)
    {
        if (antes is not null)
        {
            if (!catalogo.Buscar(antes.Guia, out var entrada))
                throw new InvalidDataException("La operación hace referencia a una guía ausente.");
            if (entrada.EnCola is { } referencia) cola.Quitar(referencia);
            if (antes.Estado == EstadoEnvio.EnTransito) cargas[IndiceUnidad(antes.Unidad!)] -= antes.Datos.Peso;
            catalogo.Quitar(antes.Guia);
        }
        if (despues is not null)
        {
            var entrada = new Entrada(despues);
            if (!catalogo.Agregar(despues.Guia, entrada)) throw new InvalidDataException("El almacén contiene guías duplicadas.");
            if (despues.Estado == EstadoEnvio.EnAlmacen) entrada.EnCola = cola.Agregar(despues);
            if (despues.Estado == EstadoEnvio.EnTransito) cargas[IndiceUnidad(despues.Unidad!)] += despues.Datos.Peso;
        }
    }

    private static Evento NuevoEvento(Cambio cambio, bool inverso = false)
    {
        string accion = inverso ? $"Deshacer {cambio.Accion.ToLowerInvariant()}" : cambio.Accion;
        var envio = inverso ? cambio.Antes : cambio.Despues;
        string estado = envio is not null ? NombreEstado(envio.Estado) : "Retirado";
        if (cambio.Lote is { } lote)
            estado = $"{lote.Antes.Length} guías · {NombreEstado((inverso ? lote.Antes : lote.Despues)[0].Estado)}";
        else if (envio is null && cambio.Movimiento is { } movimiento)
        {
            var posicion = inverso ? movimiento.Antes : movimiento.Despues;
            estado = posicion.Camino is null ? "Disponible" : "En viaje";
        }
        return new Evento(DateTimeOffset.Now, accion, cambio.Guia, estado);
    }

    public static string NombreEstado(EstadoEnvio estado) => estado switch
    {
        EstadoEnvio.EnAlmacen => "En almacén",
        EstadoEnvio.EnTransito => "En tránsito",
        EstadoEnvio.Entregado => "Entregado",
        _ => throw new ArgumentOutOfRangeException(nameof(estado))
    };

    private Envio ExigirEstado(string guia, EstadoEnvio estado)
    {
        var envio = Buscar(guia) ?? throw new InvalidOperationException("La guía no existe.");
        if (envio.Estado != estado) throw new InvalidOperationException($"La guía debe estar en estado «{NombreEstado(estado)}».");
        return envio;
    }

    private DatosEnvio Validar(DatosEnvio datos)
    {
        string guia = NormalizarGuia(datos.Guia);
        string cliente = datos.Cliente.Nombre.Trim();
        string cp = datos.Pedido.CodigoPostal.Trim();
        if (!FormatoGuia().IsMatch(guia)) throw new ArgumentException("Escribe una guía de 3 a 24 letras, dígitos o guiones.");
        if (cliente.Length is < 2 or > 100) throw new ArgumentException("Escribe un nombre de cliente de 2 a 100 caracteres.");
        if (!FormatoCodigoPostal().IsMatch(cp)) throw new ArgumentException("El código postal debe tener cinco dígitos.");
        if (datos.Peso <= 0 || datos.Peso > Flota[^1].Capacidad)
            throw new ArgumentException($"El peso debe ser mayor que cero y de hasta {Flota[^1].Capacidad:0} kg.");
        int cantidadNodos = contarNodos();
        if (!Enum.IsDefined(datos.Pedido.Urgencia) || (uint)datos.Pedido.Origen >= (uint)cantidadNodos ||
            (uint)datos.Pedido.Destino >= (uint)cantidadNodos || datos.Pedido.Origen == datos.Pedido.Destino)
            throw new ArgumentException("Selecciona una urgencia y dos nodos distintos de la red.");
        return datos with { Guia = guia, Cliente = new Cliente(cliente), Pedido = datos.Pedido with { CodigoPostal = cp } };
    }

    private static int IndiceUnidad(string id)
    {
        for (int i = 0; i < Flota.Length; i++)
            if (Flota[i].Id == id) return i;
        throw new ArgumentException("Selecciona una unidad válida.", nameof(id));
    }

    private void Guardar()
    {
        if (archivo is null) return;
        archivo.Guardar(new Instantanea(siguienteTurno, Envios.ToArray(),
            deshacer.DesdeCima().Reverse().ToArray(), bitacora.ToArray(), posiciones.ToArray()));
    }

    private void Cargar(Instantanea estado)
    {
        if (estado.Envios is null || estado.PendientesDeDeshacer is null || estado.Bitacora is null ||
            estado.SiguienteTurno <= 0) throw new InvalidDataException("El archivo del almacén está incompleto.");
        foreach (var envio in estado.Envios)
        {
            if (Validar(envio.Datos) != envio.Datos || !Enum.IsDefined(envio.Estado) ||
                envio.Turno <= 0 || envio.Turno >= estado.SiguienteTurno ||
                (envio.Estado == EstadoEnvio.EnAlmacen ? envio.Unidad is not null : envio.Unidad is null))
                throw new InvalidDataException("El archivo contiene un envío inválido.");
            Aplicar(null, envio);
        }
        for (int i = 0; i < Flota.Length; i++)
            if (cargas[i] > Flota[i].Capacidad) throw new InvalidDataException("El archivo excede la capacidad de una unidad.");
        CargarPosiciones(estado.Posiciones);
        foreach (var cambio in estado.PendientesDeDeshacer) deshacer.Apilar(cambio);
        bitacora.AddRange(estado.Bitacora);
        siguienteTurno = estado.SiguienteTurno;
    }

    // Nodos de la red demo: 0 Almacén central, 1 Hub Norte, 2 Hub Oriente, 3 Hub Sur, 4 Hub Centro,
    // 5 Zona industrial, 6 Punto Río, 7 Punto Parque, 8 Punto Sierra.
    // Desde el Almacén central hay dos corredores: Norte (1·4·6·8) y Oriente (2·5·7).
    private void CargarDemo()
    {
        const Urgencia E = Urgencia.Express, S = Urgencia.Estandar;
        foreach (var (guia, cliente, cp, peso, urgencia, origen, destino) in new (string, string, string, decimal, Urgencia, int, int)[]
        {
            // Almacén central: carga de ambos corredores, más un paquete fuera de ellos (Hub Sur).
            ("RL-1001", "Abarrotes Luna", "01090", 18.5m, S, 0, 7),
            ("RL-1002", "Clínica Río", "06700", 24, E, 0, 6),
            ("RL-1003", "Papelería Norte", "02900", 31, E, 0, 1),
            ("RL-1004", "Taller Prisma", "09820", 145, S, 0, 5),
            ("RL-1005", "Estudio Olmo", "03710", 12, S, 0, 4),
            ("RL-1006", "Mercado del Parque", "03100", 42, S, 0, 7),
            ("RL-1007", "Ferretería Norte", "02910", 95, S, 0, 1),
            ("RL-1008", "Refaccionaria Centro", "03720", 80, E, 0, 4),
            ("RL-1009", "Laboratorio Río", "06710", 60, E, 0, 6),
            ("RL-1010", "Hotel Sierra", "04510", 120, S, 0, 8),
            ("RL-1011", "Fábrica Oriente", "08400", 55, S, 0, 2),
            ("RL-1012", "Librería Sierra", "04500", 16, S, 0, 8),
            ("RL-1013", "Bodega del Parque", "03110", 90, S, 0, 7),
            ("RL-1014", "Maquiladora Delta", "09830", 210, S, 0, 5),
            ("RL-1015", "Panadería Sur", "14200", 38, S, 0, 3),
            // Hub Sur: carga pesada para llenar el camión; unas guías van por el corredor 4·6·8 y otras por 5·7.
            ("RL-1016", "Distribuidora Centro", "03730", 180, S, 3, 4),
            ("RL-1017", "Hospital del Río", "06720", 320, E, 3, 6),
            ("RL-1018", "Cooperativa Sierra", "04520", 260, S, 3, 8),
            ("RL-1019", "Supermercado Parque", "03120", 400, S, 3, 7),
            ("RL-1020", "Acerera Industrial", "09840", 150, S, 3, 5),
            ("RL-1021", "Agroinsumos Río", "06730", 280, S, 3, 6),
            ("RL-1022", "Constructora Sierra", "04530", 300, S, 3, 8),
            // Hub Norte: carga ligera para la van; la guía a Parque queda fuera del corredor 4·6·8.
            ("RL-1023", "Café Centro", "03740", 35, E, 1, 4),
            ("RL-1024", "Floristería Río", "06740", 48, S, 1, 6),
            ("RL-1025", "Artesanías Sierra", "04540", 70, S, 1, 8),
            ("RL-1026", "Juguetería Parque", "03130", 40, S, 1, 7),
            ("RL-1034", "Imprenta Oriente", "08410", 25, S, 1, 2)
        })
        {
            var datos = Validar(new DatosEnvio(guia, new Cliente(cliente), new Pedido(cp, origen, destino, urgencia), peso));
            Aplicar(null, new Envio(datos, siguienteTurno++));
        }
        // Unidades repartidas para que cada punto de partida tenga su propia opción de vehículo.
        posiciones[0] = new PosicionUnidad(1); // VH-01 Van urbana en Hub Norte
        posiciones[2] = new PosicionUnidad(3); // VH-03 Camión de carga en Hub Sur
        Guardar();
    }
}
