using RutaLog.Core;

namespace RutaLog.WinForms;

internal sealed partial class VentanaPrincipal
{
    private readonly DataGridView vertices = Vista.Tabla(("Vértice", 122), ("Tipo", 67), ("Estado", 112));
    private readonly DataGridView conexiones = Vista.Tabla(("Desde", 94), ("Hasta", 94), ("Km", 37), ("Estado", 87));
    private readonly CheckBox filtrarConexiones = new()
    {
        Text = "Solo del vértice seleccionado", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0),
        Font = Vista.Fuente(9)
    };
    private Button botonAislar = null!;
    private Button botonEditarConexion = null!;
    private MapaRed mapaConexiones = null!;
    private bool cargandoVertices;
    private int? VerticeActual => vertices.CurrentRow?.Tag as int?;

    private Control PrepararConexiones()
    {
        vertices.AccessibleName = "Vértices del grafo";
        conexiones.AccessibleName = "Tramos del grafo";
        vertices.DefaultCellStyle.Font = Vista.Fuente(8);
        conexiones.DefaultCellStyle.Font = Vista.Fuente(8);
        conexiones.Columns[2].MinimumWidth = 45;
        mapaConexiones = new MapaRed(red) { AccessibleName = "Mapa de conexiones del grafo" };
        mapaConexiones.VerticePulsado += SeleccionarVertice;

        var doble = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        doble.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        doble.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        var izquierda = Vista.Columna((SizeType.Absolute, 32), (SizeType.Percent, 100), (SizeType.Absolute, 46));
        izquierda.Margin = new Padding(0, 0, 14, 0);
        izquierda.Controls.Add(Vista.Etiqueta("Mapa del grafo", 12, true), 0, 0);
        izquierda.Controls.Add(mapaConexiones, 0, 1);
        izquierda.Controls.Add(Vista.Etiqueta("Continua · Abierto     Guiones · Cerrado\nPuntos · Aislamiento", 9, false, Vista.Secundario), 0, 2);
        doble.Controls.Add(izquierda, 0, 0);

        var derecha = Vista.Columna((SizeType.Absolute, 32), (SizeType.Percent, 45), (SizeType.Absolute, 44),
            (SizeType.Absolute, 29), (SizeType.Absolute, 31), (SizeType.Percent, 55), (SizeType.Absolute, 44));
        derecha.Controls.Add(Vista.Etiqueta("Vértices", 12, true), 0, 0);
        derecha.Controls.Add(vertices, 0, 1);
        botonAislar = Vista.Boton("Quitar aislamiento", AlternarAislamiento);
        var accionesVertices = Vista.Barra();
        accionesVertices.Controls.AddRange([Vista.Boton("Nuevo vértice", NuevoVertice, true), botonAislar]);
        derecha.Controls.Add(accionesVertices, 0, 2);
        derecha.Controls.Add(Vista.Etiqueta("Tramos de la red", 12, true), 0, 3);
        derecha.Controls.Add(filtrarConexiones, 0, 4);
        derecha.Controls.Add(conexiones, 0, 5);
        botonEditarConexion = Vista.Boton("Editar tramo", EditarConexion);
        var accionesTramos = Vista.Barra();
        accionesTramos.Controls.AddRange([Vista.Boton("Conectar vértices", () => MostrarEditorTramo(null), true), botonEditarConexion]);
        derecha.Controls.Add(accionesTramos, 0, 6);
        doble.Controls.Add(derecha, 1, 0);

        vertices.CurrentCellChanged += (_, _) =>
        {
            if (cargandoVertices) return;
            ActualizarSeleccionVertice();
            if (filtrarConexiones.Checked) RefrescarConexiones();
        };
        filtrarConexiones.CheckedChanged += (_, _) => RefrescarConexiones();
        conexiones.CurrentCellChanged += (_, _) => botonEditarConexion.Enabled = conexiones.CurrentRow is not null;
        conexiones.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) EditarConexion(); };
        RefrescarVertices(0);
        RefrescarConexiones();
        return Vista.Tarjeta(doble);
    }

    private string EstadoTramo(Tramo tramo) =>
        !tramo.Activo ? "Cerrado" : red.TieneExtremoAislado(tramo) ? "Aislamiento" : "Abierto";

    private void RefrescarVertices(int seleccionado)
    {
        var conTramos = new bool[red.Nodos.Count];
        var transitables = new bool[red.Nodos.Count];
        foreach (var tramo in red.Tramos)
        {
            conTramos[tramo.A] = conTramos[tramo.B] = true;
            if (red.EsTransitable(tramo)) transitables[tramo.A] = transitables[tramo.B] = true;
        }
        cargandoVertices = true;
        vertices.Rows.Clear();
        for (int id = 0; id < red.Nodos.Count; id++)
        {
            var nodo = red.Nodos[id];
            string estado = "Conectado";
            if (nodo.Aislado) estado = "Aislado";
            else if (!conTramos[id]) estado = "Sin conexiones";
            else if (!transitables[id]) estado = "Sin paso";
            Vista.Agregar(vertices, id, nodo.Nombre, nodo.Tipo, estado);
        }
        SeleccionarVertice(seleccionado);
        cargandoVertices = false;
        ActualizarSeleccionVertice();
    }

    private void SeleccionarVertice(int id) => vertices.CurrentCell = vertices.Rows[id].Cells[0];

    private void ActualizarSeleccionVertice()
    {
        int? id = VerticeActual;
        botonAislar.Enabled = id.HasValue;
        botonAislar.Text = id is { } seleccionado && red.Nodos[seleccionado].Aislado ? "Quitar aislamiento" : "Aislar vértice";
        mapaConexiones.VerticeSeleccionado = id;
        mapaConexiones.Invalidate();
    }

    private void RefrescarConexiones(int? tramoPreferido = null)
    {
        int? anterior = tramoPreferido ?? conexiones.CurrentRow?.Tag as int?;
        int? filtro = filtrarConexiones.Checked ? VerticeActual : null;
        conexiones.Rows.Clear();
        for (int id = 0; id < red.Tramos.Count; id++)
        {
            var tramo = red.Tramos[id];
            if (filtro.HasValue && filtro != tramo.A && filtro != tramo.B) continue;
            Vista.Agregar(conexiones, id, NombreNodo(tramo.A), NombreNodo(tramo.B), tramo.Km, EstadoTramo(tramo));
            if (id == anterior) conexiones.CurrentCell = conexiones.Rows[^1].Cells[0];
        }
        botonEditarConexion.Enabled = conexiones.Rows.Count > 0;
    }

    private void AlternarAislamiento() => Ejecutar(() =>
    {
        if (VerticeActual is not { } id) return;
        bool aislado = !red.Nodos[id].Aislado;
        red.CambiarAislamiento(id, aislado);
        RefrescarVistasRed(id);
        string nombre = NombreNodo(id);
        Estado(aislado ? $"{nombre} quedó aislado." : $"Se quitó el aislamiento de {nombre}.");
    });

    private void NuevoVertice()
    {
        var nombre = Vista.Campo("Nombre del vértice", 260);
        nombre.MaxLength = 50;
        var tipo = Vista.Selector(["Almacén", "Acopio", "Entrega"], 210, "Tipo de vértice");
        var aislado = new CheckBox { Text = "Crear aislado", AutoSize = true };
        int id = -1;
        if (!MostrarEditorRed("Nuevo vértice", "Guardar vértice", () =>
        {
            var posicion = PosicionLibre();
            id = red.AgregarNodo(new NodoLogistico(nombre.Text, tipo.Text, posicion.X, posicion.Y, aislado.Checked));
        }, ("Nombre", nombre), ("Tipo", tipo), ("Aislamiento", aislado))) return;

        origenRuta.Items.Add(NombreNodo(id));
        destinoRuta.Items.Add(NombreNodo(id));
        filtroOrigen.Items.Add(NombreNodo(id));
        filtroDestino.Items.Add(NombreNodo(id));
        RefrescarVistasRed(id);
        Estado($"{NombreNodo(id)} agregado. Usa «Conectar vértices» para crear un tramo.");
    }

    private PointF PosicionLibre()
    {
        var mejor = new PointF(.5f, .5f);
        float separacion = -1;
        int divisiones = Math.Max(8, (int)Math.Sqrt(red.Nodos.Count) + 2);
        for (int fila = 1; fila < divisiones; fila++)
        for (int columna = 1; columna < divisiones; columna++)
        {
            var punto = new PointF((float)columna / divisiones, (float)fila / divisiones);
            float distancia = red.Nodos.Min(n =>
                (n.X - punto.X) * (n.X - punto.X) + (n.Y - punto.Y) * (n.Y - punto.Y));
            if (distancia <= separacion) continue;
            mejor = punto;
            separacion = distancia;
        }
        return mejor;
    }

    private void EditarConexion()
    {
        if (conexiones.CurrentRow?.Tag is int id) MostrarEditorTramo(id);
    }

    private void MostrarEditorTramo(int? id)
    {
        var tramo = id is { } existente ? red.Tramos[existente] : null;
        var nombres = red.Nodos.Select(n => n.Nombre).ToArray();
        var desde = Vista.Selector(nombres, 245, "Vértice de origen");
        var hasta = Vista.Selector(nombres, 245, "Vértice de destino");
        desde.SelectedIndex = tramo?.A ?? VerticeActual ?? 0;
        hasta.SelectedIndex = tramo?.B ?? -1;
        desde.Enabled = hasta.Enabled = tramo is null;
        var km = new NumericUpDown
        {
            Minimum = 0, Maximum = int.MaxValue, Value = tramo?.Km ?? 1, Width = 120,
            AccessibleName = "Distancia en kilómetros"
        };
        var campos = new List<(string, Control)> { ("Desde", desde), ("Hasta", hasta), ("Distancia (km)", km) };
        using var activo = new CheckBox { Text = "Abierto al tránsito", AutoSize = true, Checked = tramo?.Activo ?? true };
        if (tramo is not null) campos.Add(("Estado", activo));
        int vertice = VerticeActual ?? 0;
        if (!MostrarEditorRed(tramo is null ? "Conectar vértices" : "Editar tramo", "Guardar tramo", () =>
        {
            if (id is { } editado)
                red.ActualizarTramo(editado, (int)km.Value, activo.Checked);
            else
            {
                if (hasta.SelectedIndex < 0) throw new ArgumentException("Selecciona el vértice de destino.");
                red.AgregarTramo(desde.SelectedIndex, hasta.SelectedIndex, (int)km.Value);
                vertice = desde.SelectedIndex;
            }
        }, campos.ToArray())) return;

        RefrescarVistasRed(vertice, id ?? red.Tramos.Count - 1);
        Estado(tramo is null ? "Tramo agregado. Se recalculó la ruta." : "Tramo actualizado. Se recalculó la ruta.");
    }

    private void RefrescarVistasRed(int vertice, int? tramo = null)
    {
        RefrescarVertices(vertice);
        RefrescarConexiones(tramo);
        RefrescarTramos(tramo ?? (tramos.CurrentRow?.Tag as int? ?? 0));
        CalcularRuta();
        RefrescarDespacho();
        RefrescarFlota();
    }

    private bool MostrarEditorRed(string titulo, string aceptar, Action guardar, params (string Etiqueta, Control Campo)[] campos)
    {
        using var dialogo = new Form
        {
            Text = titulo, ClientSize = new Size(464, 153 + campos.Length * 37), Padding = new Padding(20),
            StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, BackColor = Vista.Superficie,
            ForeColor = Vista.Tinta, AutoScaleMode = AutoScaleMode.Dpi, Font = Vista.Fuente(10)
        };
        var filas = new List<(SizeType, float)> { (SizeType.Absolute, 36) };
        filas.AddRange(campos.Select(_ => (SizeType.Absolute, 37f)));
        filas.AddRange([(SizeType.Percent, 100), (SizeType.Absolute, 40)]);
        var layout = Vista.Columna(filas.ToArray());
        dialogo.Controls.Add(layout);
        layout.Controls.Add(Vista.Etiqueta(titulo, 15, true), 0, 0);
        for (int i = 0; i < campos.Length; i++)
        {
            var (etiqueta, campo) = campos[i];
            var fila = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
            fila.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 113));
            fila.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            fila.Controls.Add(Vista.Etiqueta(etiqueta, 9, true, Vista.Secundario), 0, 0);
            campo.Anchor = AnchorStyles.Left;
            campo.Margin = new Padding(0);
            fila.Controls.Add(campo, 1, 0);
            layout.Controls.Add(fila, 0, i + 1);
        }
        var mensaje = Vista.Etiqueta("", 9, false, Vista.Advertencia);
        layout.Controls.Add(mensaje, 0, campos.Length + 1);
        var botones = Vista.Barra();
        var confirmar = Vista.Boton(aceptar, () =>
        {
            try
            {
                guardar();
                dialogo.DialogResult = DialogResult.OK;
            }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                mensaje.Text = error.Message;
            }
        }, true);
        var cancelar = Vista.Boton("Cancelar", () => dialogo.DialogResult = DialogResult.Cancel);
        botones.Controls.AddRange([confirmar, cancelar]);
        layout.Controls.Add(botones, 0, campos.Length + 2);
        dialogo.AcceptButton = confirmar;
        dialogo.CancelButton = cancelar;
        return dialogo.ShowDialog(this) == DialogResult.OK;
    }
}
