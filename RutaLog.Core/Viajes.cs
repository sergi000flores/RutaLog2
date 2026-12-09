namespace RutaLog.Core;

public sealed partial class Almacen
{
    public IEnumerable<Envio> PaquetesParaViaje(int origen, IReadOnlyList<int>? camino = null)
    {
        var destinos = camino?.Skip(1).ToHashSet();
        return Envios.Where(envio => envio.Estado == EstadoEnvio.EnAlmacen
            && envio.Datos.Pedido.Origen == origen
            && (destinos is null || destinos.Contains(envio.Datos.Pedido.Destino)));
    }

    public ResultadoRuta IniciarViaje(string unidad, RedLogistica red, int origen, int destino, IEnumerable<string> guias)
    {
        int i = IndiceUnidad(unidad);
        if (posiciones[i].Camino is not null || cargas[i] != 0 || posiciones[i].Nodo != origen)
            throw new InvalidOperationException("Selecciona una unidad disponible en el punto de partida.");
        if (origen == destino) throw new ArgumentException("Selecciona un destino final distinto al punto de partida.");
        var ruta = red.Dijkstra(origen, destino, capturarTraza: false);
        if (!ruta.Distancia.HasValue) throw new InvalidOperationException("La ruta seleccionada no está disponible.");

        var seleccion = guias.Select(NormalizarGuia).Distinct().ToArray();
        if (seleccion.Length == 0) throw new InvalidOperationException("Selecciona al menos una guía para cargar.");
        var elegibles = PaquetesParaViaje(origen, ruta.Camino).ToDictionary(envio => envio.Guia);
        var antes = seleccion.Select(guia => elegibles.TryGetValue(guia, out var envio)
            ? envio : throw new InvalidOperationException($"La guía {guia} ya no está disponible para esta ruta.")).ToArray();
        if (antes.Sum(envio => envio.Datos.Peso) > Flota[i].Capacidad)
            throw new InvalidOperationException("La carga seleccionada supera la capacidad de la unidad.");
        var destinos = antes.Select(envio => envio.Datos.Pedido.Destino).ToHashSet();
        int ultima = Array.FindLastIndex(ruta.Camino, destinos.Contains);
        if (ultima < ruta.Camino.Length - 1)
        {
            var caminoReal = ruta.Camino[..(ultima + 1)];
            ruta = ruta with { Camino = caminoReal, Distancia = red.MedirCamino(caminoReal) };
        }

        var despues = antes.Select(envio => envio with { Estado = EstadoEnvio.EnTransito, Unidad = unidad }).ToArray();
        var movimiento = new MovimientoUnidad(unidad, posiciones[i], new PosicionUnidad(origen, ruta.Camino.ToArray()));
        Confirmar(new Cambio("Salida de viaje", null, null, movimiento, new LoteEnvios(antes, despues)));
        return ruta;
    }

    public int ConfirmarLlegada(string unidad)
    {
        int i = IndiceUnidad(unidad);
        var posicion = posiciones[i];
        var paradas = ParadasPendientes(i);
        if (paradas.Length == 0) throw new InvalidOperationException("La unidad no tiene entregas pendientes en un viaje.");
        int llegada = paradas[0];
        if (llegada == posicion.Nodo)
            throw new InvalidOperationException("Registra las entregas de la parada actual antes de confirmar la siguiente.");

        var movimiento = new MovimientoUnidad(unidad, posicion, posicion with { Nodo = llegada });
        Confirmar(new Cambio("Llegada a parada", null, null, movimiento));
        return llegada;
    }

    private int[] ParadasPendientes(int i)
    {
        var posicion = posiciones[i];
        if (posicion.Camino is not { } camino || cargas[i] == 0) return [];

        string unidad = Flota[i].Id;
        var destinos = Envios
            .Where(envio => envio.Unidad == unidad && envio.Estado == EstadoEnvio.EnTransito)
            .Select(envio => envio.Datos.Pedido.Destino)
            .ToHashSet();
        return camino.SkipWhile(nodo => nodo != posicion.Nodo).Where(destinos.Contains).ToArray();
    }

    public void ReasignarUnidad(string unidad, int nodo)
    {
        if ((uint)nodo >= (uint)contarNodos()) throw new ArgumentOutOfRangeException(nameof(nodo));
        int i = IndiceUnidad(unidad);
        var posicion = posiciones[i];
        if (posicion.Camino is not null || cargas[i] != 0)
            throw new InvalidOperationException("Solo puedes reubicar una unidad disponible.");
        if (posicion.Nodo == nodo) return;
        var movimiento = new MovimientoUnidad(unidad, posicion, new PosicionUnidad(nodo));
        Confirmar(new Cambio("Reubicación de unidad", null, null, movimiento));
    }

    private void CargarPosiciones(PosicionUnidad[]? guardadas)
    {
        if (guardadas is null)
        {
            // Los archivos anteriores carecen de ubicaciones. Para la carga anterior se conoce el origen de su primera guía.
            for (int i = 0; i < Flota.Length; i++)
            {
                string unidad = Flota[i].Id;
                var anterior = Envios.Where(e => e.Unidad == unidad && e.Estado == EstadoEnvio.EnTransito).MinBy(e => e.Turno);
                if (anterior is not null) posiciones[i] = new PosicionUnidad(anterior.Datos.Pedido.Origen);
            }
            return;
        }

        if (guardadas.Length != Flota.Length) throw new InvalidDataException("El archivo de flota está incompleto.");
        for (int i = 0; i < guardadas.Length; i++)
        {
            var posicion = guardadas[i];
            if (posicion is null || (uint)posicion.Nodo >= (uint)contarNodos())
                throw new InvalidDataException("El archivo incluye una ubicación de vehículo inválida.");
            if (posicion.Camino is { } camino)
            {
                int parada = Array.IndexOf(camino, posicion.Nodo);
                if (camino.Length < 2 || parada < 0 || camino.Distinct().Count() != camino.Length
                    || camino.Any(n => (uint)n >= (uint)contarNodos()))
                    throw new InvalidDataException("El archivo incluye un itinerario de vehículo inválido.");
                string unidad = Flota[i].Id;
                if (Envios.Any(e => e.Unidad == unidad && e.Estado == EstadoEnvio.EnTransito &&
                    (e.Datos.Pedido.Origen != camino[0] || Array.IndexOf(camino, e.Datos.Pedido.Destino) < parada)))
                    throw new InvalidDataException("El archivo incluye paquetes fuera del recorrido de su unidad.");
            }
            posiciones[i] = cargas[i] == 0 ? new PosicionUnidad(posicion.Nodo) : posicion;
        }
    }
}
