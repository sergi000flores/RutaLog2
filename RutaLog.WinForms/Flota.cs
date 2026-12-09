using RutaLog.Core;

namespace RutaLog.WinForms;

internal sealed partial class VentanaPrincipal
{
    private readonly DataGridView flota = Vista.Tabla(("Unidad", 72), ("Vehículo", 105), ("Última ubicación", 145),
        ("Estado", 92), ("Próxima parada", 125), ("Carga", 93));
    private readonly DataGridView disponibilidad = Vista.Tabla(("Ubicación", 145), ("Disponibles", 105));
    private readonly DataGridView transito = Vista.Tabla(("Guía", 94), ("Destino", 148), ("Peso", 71));
    private readonly Label resumenFlota = Vista.Etiqueta("", 10, true, Vista.Secundario);
    private Button confirmarLlegada = null!;
    private Button reasignarUnidad = null!;
    private Button marcarEntrega = null!;
    private bool refrescandoFlota;
    private CargaVehicular? UnidadFlota => flota.CurrentRow?.Tag as CargaVehicular;

    private Control PrepararFlota()
    {
        flota.AccessibleName = "Ubicación de los vehículos";
        disponibilidad.AccessibleName = "Vehículos disponibles por ubicación";
        transito.AccessibleName = "Paquetes a bordo de la unidad seleccionada";
        flota.DefaultCellStyle.Font = Vista.Fuente(8);
        transito.DefaultCellStyle.Font = Vista.Fuente(8);

        confirmarLlegada = Vista.Boton("Confirmar llegada", ConfirmarLlegada, true);
        reasignarUnidad = Vista.Boton("Reasignar ubicación", ReasignarUnidad);
        marcarEntrega = Vista.Boton("Marcar entrega", Entregar);
        var acciones = Vista.Barra();
        acciones.Controls.AddRange([confirmarLlegada, reasignarUnidad, marcarEntrega]);

        var layout = Vista.Columna((SizeType.Absolute, 37), (SizeType.Absolute, 149), (SizeType.Absolute, 44), (SizeType.Percent, 100));
        layout.Controls.Add(resumenFlota, 0, 0);
        layout.Controls.Add(flota, 0, 1);
        layout.Controls.Add(acciones, 0, 2);
        var tablas = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        tablas.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43));
        tablas.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 57));
        var porUbicacion = Vista.Columna((SizeType.Absolute, 34), (SizeType.Percent, 100));
        porUbicacion.Margin = new Padding(0, 0, 12, 0);
        porUbicacion.Controls.Add(Vista.Etiqueta("Disponibilidad por ubicación", 10, true), 0, 0);
        porUbicacion.Controls.Add(disponibilidad, 0, 1);
        tablas.Controls.Add(porUbicacion, 0, 0);
        var carga = Vista.Columna((SizeType.Absolute, 34), (SizeType.Percent, 100));
        carga.Controls.Add(Vista.Etiqueta("Paquetes a bordo", 10, true), 0, 0);
        carga.Controls.Add(transito, 0, 1);
        tablas.Controls.Add(carga, 1, 0);
        layout.Controls.Add(tablas, 0, 3);

        flota.CurrentCellChanged += (_, _) => { if (!refrescandoFlota) RefrescarUnidadFlota(); };
        transito.CurrentCellChanged += (_, _) => ActualizarEntrega();
        return Vista.Tarjeta(layout);
    }

    private void RefrescarFlota()
    {
        string? id = UnidadFlota?.Vehiculo.Id;
        var unidades = almacen.Vehiculos.ToArray();
        refrescandoFlota = true;
        try
        {
            flota.Rows.Clear();
            foreach (var vehiculo in unidades)
            {
                string estado = vehiculo.Disponible ? "Disponible" : vehiculo.Camino is null ? "En tránsito" : "En viaje";
                Vista.Agregar(flota, vehiculo, vehiculo.Vehiculo.Id, vehiculo.Vehiculo.Nombre, NombreNodo(vehiculo.Nodo), estado,
                    vehiculo.SiguienteParada is { } parada ? NombreNodo(parada) : "—",
                    $"{vehiculo.Carga:0.##} / {vehiculo.Vehiculo.Capacidad:0.##} kg");
            }
            if (id is not null) SeleccionarUnidadFlota(id);
        }
        finally { refrescandoFlota = false; }

        var conteo = unidades.Where(v => v.Disponible).ToLookup(v => v.Nodo);
        disponibilidad.Rows.Clear();
        for (int i = 0; i < red.Nodos.Count; i++)
            Vista.Agregar(disponibilidad, i, NombreNodo(i), conteo[i].Count());
        RefrescarUnidadFlota();
    }

    private void SeleccionarUnidadFlota(string id)
    {
        foreach (DataGridViewRow fila in flota.Rows)
        {
            if (((CargaVehicular)fila.Tag!).Vehiculo.Id != id) continue;
            flota.CurrentCell = fila.Cells[0];
            return;
        }
    }

    private void RefrescarUnidadFlota()
    {
        var vehiculo = UnidadFlota;
        reasignarUnidad.Enabled = vehiculo?.Disponible == true;
        transito.Rows.Clear();
        bool entregasEnParada = false;
        if (vehiculo is not null)
        {
            var carga = almacen.Envios.Where(e => e.Estado == EstadoEnvio.EnTransito && e.Unidad == vehiculo.Vehiculo.Id)
                .OrderBy(e => e.Datos.Pedido.Destino != vehiculo.Nodo).ThenBy(e => e.Turno);
            foreach (var envio in carga)
            {
                Vista.Agregar(transito, envio, envio.Guia, NombreNodo(envio.Datos.Pedido.Destino), PesoTexto(envio));
                entregasEnParada |= envio.Datos.Pedido.Destino == vehiculo.Nodo;
            }
        }
        confirmarLlegada.Enabled = vehiculo?.SiguienteParada.HasValue == true && !entregasEnParada;
        resumenFlota.Text = vehiculo?.SiguienteParada is { } siguiente
            ? $"{vehiculo.Vehiculo.Id} · Próxima parada {NombreNodo(siguiente)} · Última entrega {NombreNodo(vehiculo.UltimaEntrega!.Value)}"
            : "Las ubicaciones se actualizan al confirmar una llegada o reasignar una unidad.";
        if (vehiculo?.Camino is not null && entregasEnParada)
            resumenFlota.Text = $"{vehiculo.Vehiculo.Id} · Registra las entregas en {NombreNodo(vehiculo.Nodo)}.";
        ActualizarEntrega();
    }

    private void ActualizarEntrega()
    {
        var vehiculo = UnidadFlota;
        marcarEntrega.Enabled = vehiculo is not null && transito.CurrentRow?.Tag is Envio envio
            && (vehiculo.Camino is null || envio.Datos.Pedido.Destino == vehiculo.Nodo);
    }

    private void ConfirmarLlegada() => Ejecutar(() =>
    {
        if (UnidadFlota is not { } vehiculo) return;
        int nodo = almacen.ConfirmarLlegada(vehiculo.Vehiculo.Id);
        RefrescarOperaciones();
        Estado($"{vehiculo.Vehiculo.Id} llegó a {NombreNodo(nodo)}.");
    });

    private void Entregar() => Ejecutar(() =>
    {
        var envio = Seleccion(transito);
        almacen.Entregar(envio.Guia);
        RefrescarOperaciones();
        Estado($"Guía {envio.Guia} entregada en {NombreNodo(envio.Datos.Pedido.Destino)}.");
    });

    private void ReasignarUnidad()
    {
        if (UnidadFlota is not { Disponible: true } vehiculo) return;
        string id = vehiculo.Vehiculo.Id;
        var destino = Vista.Selector(red.Nodos.Select(n => n.Nombre), 270, "Nueva ubicación");
        destino.SelectedIndex = vehiculo.Nodo;
        if (!MostrarEditorRed($"Reasignar {id}", "Guardar ubicación", () => almacen.ReasignarUnidad(id, destino.SelectedIndex),
            ("Ubicación", destino))) return;
        RefrescarOperaciones();
        Estado($"Se actualizó la ubicación de {id}.");
    }
}
