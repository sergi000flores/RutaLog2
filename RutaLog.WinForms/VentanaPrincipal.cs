using RutaLog.Core;

namespace RutaLog.WinForms;

internal sealed partial class VentanaPrincipal : Form
{
    private readonly Almacen almacen;
    private readonly RedLogistica red;
    private readonly Panel area = new() { Dock = DockStyle.Fill, Margin = new Padding(0) };
    private readonly Label titulo = Vista.Etiqueta("", 23, true);
    private readonly Label bajada = Vista.Etiqueta("", 10, false, Vista.Secundario);
    private readonly Label aviso = Vista.Etiqueta("Listo", 9, false, Vista.Secundario);
    private readonly List<(Button Boton, Control Pagina, string Titulo, string Bajada)> secciones = [];

    private readonly Label[] indicadores = [
        Vista.Etiqueta("", 23, true), Vista.Etiqueta("", 23, true), Vista.Etiqueta("", 23, true), Vista.Etiqueta("", 23, true)
    ];
    private readonly DataGridView muestra = Vista.Tabla(("Guía", 76), ("Cliente", 134), ("Urgencia", 75), ("Peso", 64), ("Estado", 89));
    private readonly Label prioridadResumen = Vista.Etiqueta("", 17, true);
    private readonly Label detalleResumen = Vista.Etiqueta("", 10, false, Vista.Secundario);

    private readonly DataGridView catalogo = Vista.Tabla(("Guía", 78), ("Cliente", 140), ("CP", 60), ("Peso", 66), ("Urgencia", 80), ("Destino", 107), ("Estado", 90));
    private readonly TextBox guiaConsulta = Vista.Campo("Guía para búsqueda exacta", 165);
    private readonly ComboBox ordenar = Vista.Selector(["Orden de ingreso", "Peso ascendente", "Código postal", "Urgencia"], 156, "Orden del catálogo");
    private readonly Label trazaHash = Vista.Etiqueta("", 9, false, Vista.Secundario);
    private readonly Label colisionHash = Vista.Etiqueta("", 9, false, Vista.Secundario);

    private readonly DataGridView bitacora = Vista.Tabla(("Fecha y hora", 122), ("Operación", 138), ("Guía o unidad", 105), ("Estado resultante", 109));
    private readonly Label cima = Vista.Etiqueta("", 11, true);
    private Button? botonDeshacer;
    private int indiceFlota;

    public VentanaPrincipal(Almacen almacen, RedLogistica red)
    {
        this.almacen = almacen;
        this.red = red;
        Text = "RutaLog | Operaciones logísticas";
        Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Font = Vista.Fuente(10);
        BackColor = Vista.Fondo;
        ForeColor = Vista.Tinta;
        ClientSize = new Size(1240, 746);
        MinimumSize = new Size(1060, 680);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        PrepararVentana();
        RefrescarOperaciones();
        Mostrar(0);
    }

    private void PrepararVentana()
    {
        var marco = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        marco.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 211));
        marco.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Controls.Add(marco);

        var lateral = Vista.Columna((SizeType.Absolute, 100), (SizeType.Percent, 100), (SizeType.Absolute, 76));
        lateral.BackColor = Vista.CafeOscuro;
        lateral.Padding = new Padding(16, 12, 16, 12);
        var nombreApp = Vista.Etiqueta("RutaLog", 19, true, Vista.Superficie);
        var subtituloApp = Vista.Etiqueta("Operaciones\nlogísticas", 8, false, Vista.CafeClaro);
        var marca = Vista.Columna((SizeType.Absolute, Math.Max(44, nombreApp.Font.Height + 3)), (SizeType.Percent, 100));
        marca.Padding = new Padding(11, 5, 0, 0);
        marca.Controls.Add(nombreApp, 0, 0);
        marca.Controls.Add(subtituloApp, 0, 1);
        lateral.Controls.Add(marca, 0, 0);
        var menu = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            Padding = new Padding(0, 7, 0, 0), Margin = new Padding(0)
        };
        lateral.Controls.Add(menu, 0, 1);
        var pie = Vista.Columna((SizeType.Absolute, 26), (SizeType.Absolute, 22));
        pie.Padding = new Padding(11, 4, 0, 0);
        pie.Controls.Add(Vista.Etiqueta("Estructura de Datos", 10, true, Vista.Superficie), 0, 0);
        pie.Controls.Add(Vista.Etiqueta("AED-1026", 9, false, Vista.CafeClaro), 0, 1);
        lateral.Controls.Add(pie, 0, 2);
        marco.Controls.Add(lateral, 0, 0);

        var cuerpo = Vista.Columna((SizeType.Absolute, Math.Max(44, titulo.Font.Height + 7)),
            (SizeType.Absolute, 34), (SizeType.Percent, 100), (SizeType.Absolute, 26));
        cuerpo.Padding = new Padding(23, 16, 23, 10);
        cuerpo.Controls.Add(titulo, 0, 0);
        cuerpo.Controls.Add(bajada, 0, 1);
        cuerpo.Controls.Add(area, 0, 2);
        cuerpo.Controls.Add(aviso, 0, 3);
        marco.Controls.Add(cuerpo, 1, 0);

        AgregarSeccion(menu, "Resumen", "Panel de operaciones", "Inventario de envíos, estado de la flota y próxima salida.", PrepararResumen());
        AgregarSeccion(menu, "Catálogo", "Catálogo de envíos", "Alta, baja y búsqueda exacta por guía con traza del índice hash.", PrepararCatalogo());
        AgregarSeccion(menu, "Despacho", "Preparar viaje", "Elige el punto de partida, el destino final y la carga del vehículo.", PrepararDespacho());
        AgregarSeccion(menu, "Red logística", "Red logística", "Calcula el camino mínimo y exporta la hoja de ruta.", PrepararRutas());
        AgregarSeccion(menu, "Conexiones", "Conexiones del grafo", "Agrega vértices y edita los tramos que los conectan.", PrepararConexiones());
        indiceFlota = secciones.Count;
        AgregarSeccion(menu, "Flota", "Flota y entregas", "Consulta ubicaciones, confirma llegadas y registra las entregas de cada unidad.", PrepararFlota());
        AgregarSeccion(menu, "Rendimiento", "Banco de rendimiento", "Compara CPU, tiempo transcurrido y operaciones de 10,000 a 100,000 registros.", PrepararRendimiento());
        AgregarSeccion(menu, "Bitácora", "Bitácora y reversión", "Consulta la traza transaccional y revierte el último cambio disponible.", PrepararBitacora());
    }

    private void AgregarSeccion(FlowLayoutPanel menu, string nombre, string encabezado, string descripcion, Control pagina)
    {
        int indice = secciones.Count;
        var boton = new Button
        {
            Text = nombre, Width = 175, Height = 43, BackColor = Vista.CafeOscuro, ForeColor = Vista.CafeClaro,
            TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(13, 0, 0, 0), FlatStyle = FlatStyle.Flat,
            Margin = new Padding(0, 0, 0, 5), Font = Vista.Fuente(10, FontStyle.Bold), Cursor = Cursors.Hand
        };
        boton.FlatAppearance.BorderSize = 0;
        boton.Click += (_, _) => Mostrar(indice);
        menu.Controls.Add(boton);
        pagina.Dock = DockStyle.Fill;
        pagina.Visible = false;
        area.Controls.Add(pagina);
        secciones.Add((boton, pagina, encabezado, descripcion));
    }

    private void Mostrar(int indice)
    {
        area.SuspendLayout();
        for (int i = 0; i < secciones.Count; i++)
        {
            var seccion = secciones[i];
            bool seleccionada = i == indice;
            seccion.Pagina.Visible = seleccionada;
            seccion.Boton.BackColor = seleccionada ? Vista.Verde : Vista.CafeOscuro;
            seccion.Boton.ForeColor = seleccionada ? Vista.Superficie : Vista.CafeClaro;
            seccion.Boton.FlatAppearance.MouseOverBackColor = seleccionada ? Vista.VerdeOscuro : Vista.CafeHover;
        }
        var actual = secciones[indice];
        actual.Pagina.BringToFront();
        titulo.Text = actual.Titulo;
        bajada.Text = actual.Bajada;
        area.ResumeLayout();
    }

    private Control PrepararResumen()
    {
        var layout = Vista.Columna((SizeType.Absolute, 108), (SizeType.Absolute, 8), (SizeType.Percent, 100));
        var kpis = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Margin = new Padding(0) };
        var nombres = new[] { "Guías registradas", "En almacén", "En tránsito", "Entregadas" };
        for (int i = 0; i < nombres.Length; i++)
        {
            kpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            var interior = Vista.Columna((SizeType.Absolute, 24), (SizeType.Percent, 100));
            interior.Controls.Add(Vista.Etiqueta(nombres[i], 10, true, Vista.Secundario), 0, 0);
            interior.Controls.Add(indicadores[i], 0, 1);
            var tarjeta = Vista.Tarjeta(interior, 15);
            tarjeta.Margin = new Padding(0, 0, i == nombres.Length - 1 ? 0 : 9, 8);
            kpis.Controls.Add(tarjeta, i, 0);
        }
        var doble = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        doble.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 67));
        doble.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
        var inventario = Vista.Columna((SizeType.Absolute, 42), (SizeType.Percent, 100));
        inventario.Controls.Add(Vista.Etiqueta("Últimas guías", 14, true), 0, 0);
        inventario.Controls.Add(muestra, 0, 1);
        var tarjetaInventario = Vista.Tarjeta(inventario);
        tarjetaInventario.Margin = new Padding(0, 0, 10, 0);
        doble.Controls.Add(tarjetaInventario, 0, 0);
        var seguimiento = Vista.Columna((SizeType.Absolute, 43), (SizeType.Absolute, 39), (SizeType.Absolute, 55),
            (SizeType.Absolute, 48), (SizeType.Absolute, 48), (SizeType.Percent, 100));
        seguimiento.Controls.Add(Vista.Etiqueta("Próxima salida", 14, true), 0, 0);
        seguimiento.Controls.Add(prioridadResumen, 0, 1);
        seguimiento.Controls.Add(detalleResumen, 0, 2);
        var ir = Vista.Boton("Abrir despacho", () => Mostrar(2), true);
        ir.Dock = DockStyle.Top;
        seguimiento.Controls.Add(ir, 0, 3);
        var nuevo = Vista.Boton("Registrar envío", () => EditarEnvio(null));
        nuevo.Dock = DockStyle.Top;
        seguimiento.Controls.Add(nuevo, 0, 4);
        doble.Controls.Add(Vista.Tarjeta(seguimiento), 1, 0);
        layout.Controls.Add(kpis, 0, 0);
        layout.Controls.Add(doble, 0, 2);
        muestra.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) AbrirRuta((Envio)muestra.Rows[e.RowIndex].Tag!); };
        return layout;
    }

    private Control PrepararCatalogo()
    {
        var layout = Vista.Columna((SizeType.Absolute, 41), (SizeType.Absolute, 43), (SizeType.Percent, 100),
            (SizeType.Absolute, 23), (SizeType.Absolute, 21));
        var acciones = Vista.Barra();
        acciones.Controls.AddRange([
            Vista.Boton("Nuevo envío", () => EditarEnvio(null), true),
            Vista.Boton("Editar", () => Ejecutar(() => EditarEnvio(Seleccion(catalogo)))),
            Vista.Boton("Eliminar", Eliminar),
            Vista.Boton("Ver ruta", () => Ejecutar(() => AbrirRuta(Seleccion(catalogo))))
        ]);
        guiaConsulta.PlaceholderText = "Ej. RL-1002";
        guiaConsulta.MaxLength = 24;
        guiaConsulta.CharacterCasing = CharacterCasing.Upper;
        guiaConsulta.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            BuscarGuia();
            e.SuppressKeyPress = true;
        };
        var filtros = Vista.Barra();
        var etiqueta = Vista.Texto("Orden", 9, true, Vista.Secundario);
        etiqueta.Margin = new Padding(12, 11, 7, 0);
        filtros.Controls.AddRange([guiaConsulta, Vista.Boton("Buscar guía", BuscarGuia), Vista.Boton("Ver todas", RestablecerConsulta), etiqueta, ordenar]);
        ordenar.SelectedIndexChanged += (_, _) => RefrescarCatalogo();
        layout.Controls.Add(acciones, 0, 0);
        layout.Controls.Add(filtros, 0, 1);
        layout.Controls.Add(catalogo, 0, 2);
        layout.Controls.Add(trazaHash, 0, 3);
        layout.Controls.Add(colisionHash, 0, 4);
        return Vista.Tarjeta(layout);
    }

    private Control PrepararBitacora()
    {
        var layout = Vista.Columna((SizeType.Absolute, 43), (SizeType.Absolute, 34), (SizeType.Percent, 100));
        var acciones = Vista.Barra();
        botonDeshacer = Vista.Boton("Deshacer último cambio", Deshacer, true);
        acciones.Controls.Add(botonDeshacer);
        layout.Controls.Add(acciones, 0, 0);
        layout.Controls.Add(cima, 0, 1);
        layout.Controls.Add(bitacora, 0, 2);
        return Vista.Tarjeta(layout);
    }

    private void RefrescarOperaciones()
    {
        var envios = almacen.Envios.ToArray();
        Ordenacion.QuickSort(envios, (a, b) => b.Turno.CompareTo(a.Turno));
        indicadores[0].Text = envios.Length.ToString("N0");
        indicadores[1].Text = almacen.Pendientes.ToString("N0");
        indicadores[2].Text = envios.Count(e => e.Estado == EstadoEnvio.EnTransito).ToString("N0");
        indicadores[3].Text = envios.Count(e => e.Estado == EstadoEnvio.Entregado).ToString("N0");
        var siguiente = almacen.Proximo;
        prioridadResumen.Text = siguiente?.Guia ?? "Cola vacía";
        detalleResumen.Text = siguiente is null ? "Registra un envío para comenzar."
            : $"{UrgenciaTexto(siguiente)} · {PesoTexto(siguiente)}\nDestino {NombreNodo(siguiente.Datos.Pedido.Destino)}";
        muestra.Rows.Clear();
        foreach (var envio in envios.Take(12))
            Vista.Agregar(muestra, envio, envio.Guia, envio.Datos.Cliente.Nombre, UrgenciaTexto(envio), PesoTexto(envio), Almacen.NombreEstado(envio.Estado));

        RefrescarDespacho();
        RefrescarFlota();
        bitacora.Rows.Clear();
        foreach (var e in almacen.Eventos)
            Vista.Agregar(bitacora, e, e.Hora.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss"), e.Accion, e.Guia, e.Estado);
        cima.Text = almacen.UltimaAccion is { } accion ? $"Último cambio reversible · {accion}" : "La pila de reversión está vacía.";
        if (botonDeshacer is not null) botonDeshacer.Enabled = almacen.UltimaAccion is not null;
        RefrescarCatalogo();
    }

    private void RefrescarCatalogo()
    {
        string? seleccionada = (catalogo.CurrentRow?.Tag as Envio)?.Guia;
        var datos = almacen.Envios.ToArray();
        var comparador = ordenar.SelectedIndex == 0
            ? new Comparison<Envio>((a, b) => a.Turno.CompareTo(b.Turno))
            : Ordenacion.Comparador((CriterioOrden)(ordenar.SelectedIndex - 1));
        Ordenacion.QuickSort(datos, comparador);
        catalogo.Rows.Clear();
        foreach (var envio in datos)
            Vista.Agregar(catalogo, envio, envio.Guia, envio.Datos.Cliente.Nombre, envio.Datos.Pedido.CodigoPostal,
                PesoTexto(envio), UrgenciaTexto(envio), NombreNodo(envio.Datos.Pedido.Destino), Almacen.NombreEstado(envio.Estado));
        if (seleccionada is not null) SeleccionarGuia(seleccionada);
        trazaHash.Text = $"{almacen.Count:N0} guías · {almacen.CapacidadIndice:N0} cubetas · carga {almacen.FactorCarga:P1}";
        colisionHash.Text = "Busca una guía para examinar su cubeta y las claves comparadas.";
    }

    private void BuscarGuia() => Ejecutar(() =>
    {
        if (string.IsNullOrWhiteSpace(guiaConsulta.Text)) throw new ArgumentException("Escribe una guía para buscar.");
        string guia = Almacen.NormalizarGuia(guiaConsulta.Text);
        var traza = almacen.Trazar(guia);
        string claves = traza.Visitadas.Length == 0 ? "cubeta vacía" : string.Join(" → ", traza.Visitadas);
        trazaHash.Text = $"FNV-1a {traza.Hash} · cubeta {traza.Cubeta} de {almacen.CapacidadIndice} · {traza.Visitadas.Length} comparación(es)";
        colisionHash.Text = $"{(traza.Encontrada ? "Encontrada" : "Sin coincidencia")} · {claves}";
        if (traza.Encontrada) SeleccionarGuia(guia);
        else catalogo.ClearSelection();
        Estado(traza.Encontrada ? $"Guía {guia} localizada." : $"La guía {guia} no existe.");
    });

    private void SeleccionarGuia(string guia)
    {
        foreach (DataGridViewRow fila in catalogo.Rows)
        {
            if (fila.Tag is not Envio envio || envio.Guia != guia) continue;
            catalogo.ClearSelection();
            catalogo.CurrentCell = fila.Cells[0];
            fila.Selected = true;
            catalogo.FirstDisplayedScrollingRowIndex = fila.Index;
            break;
        }
    }

    private void RestablecerConsulta() { guiaConsulta.Clear(); RefrescarCatalogo(); }
    private static Envio Seleccion(DataGridView tabla) => tabla.SelectedRows.Count > 0 && tabla.SelectedRows[0].Tag is Envio envio
        ? envio : throw new InvalidOperationException("Selecciona un envío en la tabla.");

    private void EditarEnvio(Envio? envio)
    {
        if (envio is { Estado: not EstadoEnvio.EnAlmacen })
            throw new InvalidOperationException("Solo se editan envíos en almacén.");
        using var dialogo = new EditorEnvio(red, envio, datos =>
        {
            if (envio is null) almacen.Registrar(datos);
            else almacen.Editar(envio.Guia, datos);
        });
        if (dialogo.ShowDialog(this) != DialogResult.OK) return;
        RefrescarOperaciones();
        Estado(envio is null ? "Envío registrado." : $"Guía {envio.Guia} actualizada.");
    }

    private void Eliminar() => Ejecutar(() =>
    {
        var envio = Seleccion(catalogo);
        if (envio.Estado != EstadoEnvio.EnAlmacen) throw new InvalidOperationException("Solo se eliminan envíos en almacén.");
        if (MessageBox.Show(this, $"¿Dar de baja la guía {envio.Guia}? Puedes recuperarla desde Bitácora.",
            "Baja de envío", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
        almacen.Eliminar(envio.Guia);
        RefrescarOperaciones();
        Estado($"Guía {envio.Guia} retirada del catálogo y de la cola.");
    });

    private void Deshacer() => Ejecutar(() =>
    {
        string? accion = almacen.UltimaAccion;
        if (!almacen.Deshacer()) { Estado("La pila de reversión está vacía."); return; }
        RefrescarOperaciones();
        Estado($"Cambio revertido · {accion}");
    });

    private string NombreNodo(int id) => red.Nodos[id].Nombre;
    private static string UrgenciaTexto(Envio envio) => envio.Datos.Pedido.Urgencia == Urgencia.Express ? "Express" : "Estándar";
    private static string PesoTexto(Envio envio) => $"{envio.Datos.Peso:0.##} kg";

    private void Ejecutar(Action accion)
    {
        try { accion(); }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            Estado(error.Message, true);
            MessageBox.Show(this, error.Message, "RutaLog", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void Estado(string mensaje, bool error = false)
    {
        aviso.Text = mensaje;
        aviso.ForeColor = error ? Vista.Advertencia : Vista.Secundario;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Control | Keys.N: EditarEnvio(null); return true;
            case Keys.Control | Keys.F: Mostrar(1); guiaConsulta.Focus(); return true;
            case Keys.Control | Keys.Z: Deshacer(); return true;
            default: return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
