using RutaLog.Core;

namespace RutaLog.WinForms;

internal sealed partial class VentanaPrincipal
{
    private sealed record OpcionUnidad(Vehiculo Vehiculo)
    {
        public override string ToString() => $"{Vehiculo.Id} · {Vehiculo.Nombre}";
    }

    private readonly DataGridView cola = Vista.Tabla(("Guía", 88), ("Urgencia", 84), ("Peso", 70), ("Destino", 160), ("Parada", 70));
    private readonly Label resumenViaje = Vista.Etiqueta("", 10, true);
    private readonly Label resumenCarga = Vista.Etiqueta("", 9, true, Vista.Secundario);
    private ComboBox filtroOrigen = null!;
    private ComboBox filtroDestino = null!;
    private ComboBox unidad = null!;
    private Button verViaje = null!;
    private Button sugerirCarga = null!;
    private Button iniciarViaje = null!;
    private ResultadoRuta? rutaViaje;
    private bool refrescandoDespacho;
    private Vehiculo? UnidadElegida => (unidad.SelectedItem as OpcionUnidad)?.Vehiculo;

    private Control PrepararDespacho()
    {
        var nombres = red.Nodos.Select(n => n.Nombre).ToArray();
        filtroOrigen = Vista.Selector(["Selecciona origen", .. nombres], 185, "Punto de partida");
        filtroDestino = Vista.Selector(["Selecciona destino", .. nombres], 185, "Destino final");
        unidad = Vista.Selector([], 220, "Vehículos disponibles en el punto de partida");
        unidad.DropDownWidth = 290;
        var filtros = Vista.Barra();
        filtros.Controls.AddRange([Rotulo("Punto de partida"), filtroOrigen, Rotulo("Destino final"), filtroDestino]);

        verViaje = Vista.Boton("Ver ruta", () => AbrirRuta(filtroOrigen.SelectedIndex - 1, filtroDestino.SelectedIndex - 1));
        sugerirCarga = Vista.Boton("Sugerir carga", SugerirCarga);
        iniciarViaje = Vista.Boton("Iniciar viaje", IniciarViaje, true);
        var acciones = Vista.Barra();
        acciones.Controls.AddRange([unidad, verViaje, sugerirCarga, iniciarViaje]);

        cola.AccessibleName = "Paquetes disponibles para el viaje";
        cola.ReadOnly = false;
        foreach (DataGridViewColumn columna in cola.Columns) columna.ReadOnly = true;
        cola.Columns.Insert(0, new DataGridViewCheckBoxColumn
        {
            HeaderText = "Cargar", FillWeight = 64, MinimumWidth = 65, SortMode = DataGridViewColumnSortMode.NotSortable
        });
        cola.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (cola.IsCurrentCellDirty && cola.CurrentCell is DataGridViewCheckBoxCell)
                cola.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        cola.CellValueChanged += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex == 0 && !refrescandoDespacho) RefrescarCarga();
        };

        var layout = Vista.Columna((SizeType.Absolute, 44), (SizeType.Absolute, 52), (SizeType.Absolute, 44),
            (SizeType.Absolute, 32), (SizeType.Percent, 100));
        layout.Controls.Add(filtros, 0, 0);
        layout.Controls.Add(resumenViaje, 0, 1);
        layout.Controls.Add(acciones, 0, 2);
        layout.Controls.Add(resumenCarga, 0, 3);
        layout.Controls.Add(cola, 0, 4);

        filtroOrigen.SelectedIndexChanged += (_, _) =>
        {
            if (filtroDestino.SelectedIndex > 0) filtroDestino.SelectedIndex = 0;
            else RefrescarDespacho();
        };
        filtroDestino.SelectedIndexChanged += (_, _) => RefrescarDespacho();
        unidad.SelectedIndexChanged += (_, _) =>
        {
            if (!refrescandoDespacho) RefrescarCarga();
        };
        return Vista.Tarjeta(layout);
    }

    private void RefrescarDespacho()
    {
        int origen = filtroOrigen.SelectedIndex - 1;
        int destino = filtroDestino.SelectedIndex - 1;
        filtroDestino.Enabled = origen >= 0;
        rutaViaje = origen >= 0 && destino >= 0 && origen != destino
            ? red.Dijkstra(origen, destino, capturarTraza: false)
            : null;
        bool hayRuta = rutaViaje?.Distancia.HasValue == true;
        resumenViaje.ForeColor = hayRuta ? Vista.Verde : Vista.Secundario;
        if (hayRuta)
            resumenViaje.Text = $"{rutaViaje!.Distancia} km · {string.Join(" → ", rutaViaje.Camino.Select(NombreNodo))}";
        else if (origen < 0)
            resumenViaje.Text = "Elige el punto de partida para ver sus paquetes.";
        else if (destino < 0)
            resumenViaje.Text = "Elige el destino final para incluir los paquetes de las paradas del recorrido.";
        else if (origen == destino)
            resumenViaje.Text = "Elige un destino final distinto al punto de partida.";
        else
            resumenViaje.Text = $"Sin ruta entre {NombreNodo(origen)} y {NombreNodo(destino)}.";

        var disponibles = almacen.Vehiculos.Where(v => v.Nodo == origen && v.Disponible).ToArray();
        var paquetes = origen < 0 ? [] : almacen.PaquetesParaViaje(origen, destino < 0 ? null : rutaViaje?.Camino ?? []).ToArray();
        Ordenacion.QuickSort(paquetes, Almacen.CompararTurno);
        string? anterior = UnidadElegida?.Id;
        refrescandoDespacho = true;
        try
        {
            unidad.Items.Clear();
            foreach (var vehiculo in disponibles) unidad.Items.Add(new OpcionUnidad(vehiculo.Vehiculo));
            int indice = Array.FindIndex(disponibles, v => v.Vehiculo.Id == anterior);
            if (disponibles.Length > 0) unidad.SelectedIndex = Math.Max(0, indice);
            unidad.Enabled = disponibles.Length > 0;

            cola.Rows.Clear();
            foreach (var envio in paquetes)
            {
                int parada = hayRuta ? Array.IndexOf(rutaViaje!.Camino, envio.Datos.Pedido.Destino) : -1;
                Vista.Agregar(cola, envio, false, envio.Guia, UrgenciaTexto(envio), PesoTexto(envio),
                    NombreNodo(envio.Datos.Pedido.Destino), parada > 0 ? parada.ToString() : "—");
            }
        }
        finally { refrescandoDespacho = false; }
        RefrescarCarga();
    }

    private Envio[] CargaElegida() => cola.Rows.Cast<DataGridViewRow>()
        .Where(fila => fila.Cells[0].Value is true)
        .Select(fila => (Envio)fila.Tag!).ToArray();

    private void RefrescarCarga()
    {
        bool hayRuta = rutaViaje?.Distancia.HasValue == true;
        var vehiculo = UnidadElegida;
        var carga = CargaElegida();
        decimal peso = carga.Sum(envio => envio.Datos.Peso);
        verViaje.Enabled = hayRuta;
        sugerirCarga.Enabled = hayRuta && vehiculo is not null && cola.Rows.Count > 0;
        cola.Columns[0].ReadOnly = !sugerirCarga.Enabled;
        iniciarViaje.Enabled = hayRuta && vehiculo is not null && carga.Length > 0 && peso <= vehiculo.Capacidad;
        resumenCarga.ForeColor = vehiculo is not null && peso > vehiculo.Capacidad ? Vista.Advertencia : Vista.Secundario;
        resumenCarga.Text = filtroOrigen.SelectedIndex <= 0 ? "" : vehiculo is null
            ? $"{cola.Rows.Count} paquetes · 0 unidades disponibles en el origen. Consulta Flota."
            : $"{cola.Rows.Count} paquetes · {unidad.Items.Count} unidades disponibles · {peso:0.##} / {vehiculo.Capacidad:0.##} kg seleccionados";
    }

    private void SugerirCarga()
    {
        decimal libre = UnidadElegida!.Capacidad;
        refrescandoDespacho = true;
        try
        {
            foreach (DataGridViewRow fila in cola.Rows)
            {
                var envio = (Envio)fila.Tag!;
                bool cabe = envio.Datos.Peso <= libre;
                fila.Cells[0].Value = cabe;
                if (cabe) libre -= envio.Datos.Peso;
            }
        }
        finally { refrescandoDespacho = false; }
        RefrescarCarga();
    }

    private void IniciarViaje() => Ejecutar(() =>
    {
        var vehiculo = UnidadElegida ?? throw new InvalidOperationException("Selecciona una unidad disponible en el origen.");
        var carga = CargaElegida();
        var ruta = almacen.IniciarViaje(vehiculo.Id, red, filtroOrigen.SelectedIndex - 1, filtroDestino.SelectedIndex - 1,
            carga.Select(envio => envio.Guia));
        RefrescarOperaciones();
        SeleccionarUnidadFlota(vehiculo.Id);
        Mostrar(indiceFlota);
        Estado($"{vehiculo.Id} en viaje · {carga.Length} guías · Última entrega: {NombreNodo(ruta.Camino[^1])} · {ruta.Distancia} km.");
    });
}
