using System.Drawing.Drawing2D;

namespace RutaLog.WinForms;

internal static class Vista
{
    public static readonly Color Fondo = ColorTranslator.FromHtml("#F7F3EE");
    public static readonly Color Superficie = Color.White;
    public static readonly Color Tinta = ColorTranslator.FromHtml("#312319");
    public static readonly Color Secundario = ColorTranslator.FromHtml("#695343");
    public static readonly Color Borde = ColorTranslator.FromHtml("#E7D9CD");
    public static readonly Color CafeOscuro = ColorTranslator.FromHtml("#39291F");
    public static readonly Color CafeHover = ColorTranslator.FromHtml("#533B2C");
    public static readonly Color CafeClaro = ColorTranslator.FromHtml("#F4E8DD");
    public static readonly Color Cafe = ColorTranslator.FromHtml("#765540");
    public static readonly Color CafeLinea = ColorTranslator.FromHtml("#987D68");
    public static readonly Color Verde = ColorTranslator.FromHtml("#286344");
    public static readonly Color VerdeOscuro = ColorTranslator.FromHtml("#204F36");
    public static readonly Color VerdeClaro = ColorTranslator.FromHtml("#E6F0E9");
    public static readonly Color Advertencia = ColorTranslator.FromHtml("#844729");

    public static Font Fuente(float tamano, FontStyle estilo = FontStyle.Regular) => new("Segoe UI", tamano, estilo);

    public static Label Texto(string valor, float tamano = 10, bool negrita = false, Color? color = null) => new()
    {
        Text = valor, Font = Fuente(tamano, negrita ? FontStyle.Bold : FontStyle.Regular),
        ForeColor = color ?? Tinta, AutoSize = true, Margin = new Padding(0)
    };

    public static Label Etiqueta(string texto, float tamano = 10, bool negrita = false, Color? color = null)
    {
        var etiqueta = Texto(texto, tamano, negrita, color);
        etiqueta.AutoSize = false;
        etiqueta.Dock = DockStyle.Fill;
        etiqueta.TextAlign = ContentAlignment.MiddleLeft;
        etiqueta.AutoEllipsis = true;
        return etiqueta;
    }

    public static Button Boton(string texto, Action accion, bool principal = false) =>
        BotonBase(texto, (_, _) => accion(), principal);

    public static Button BotonBase(string texto, EventHandler accion, bool principal = false)
    {
        var boton = new Button
        {
            Text = texto, AutoSize = true, Height = 34, Padding = new Padding(10, 0, 10, 0),
            MinimumSize = new Size(52, 34), Margin = new Padding(0, 3, 8, 3),
            BackColor = principal ? Verde : Superficie, ForeColor = principal ? Superficie : Tinta,
            Font = Fuente(9, FontStyle.Bold), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand
        };
        boton.FlatAppearance.BorderColor = principal ? Verde : Borde;
        boton.FlatAppearance.MouseOverBackColor = principal ? VerdeOscuro : Fondo;
        boton.Click += accion;
        return boton;
    }

    public static TableLayoutPanel Columna(params (SizeType Tipo, float Alto)[] filas)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = filas.Length, Margin = new Padding(0)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var fila in filas) panel.RowStyles.Add(new RowStyle(fila.Tipo, fila.Alto));
        return panel;
    }

    public static FlowLayoutPanel Barra() => new()
    {
        Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight,
        WrapContents = false, Margin = new Padding(0), AutoScroll = false
    };

    public static Panel Tarjeta(Control interior, int relleno = 14) => new()
    {
        Dock = DockStyle.Fill, BackColor = Superficie,
        Padding = new Padding(relleno), Margin = new Padding(0),
        Controls = { interior }
    };

    public static DataGridView Tabla(params (string Titulo, float Peso)[] columnas)
    {
        var tabla = new DataGridView
        {
            Dock = DockStyle.Fill, BackgroundColor = Superficie, BorderStyle = BorderStyle.None,
            GridColor = Borde, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None, RowHeadersVisible = false,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
            ReadOnly = true, MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, RowTemplate = { Height = 36 },
            ColumnHeadersHeight = 36, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            EnableHeadersVisualStyles = false, Margin = new Padding(0),
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Fondo, ForeColor = Secundario, SelectionBackColor = Fondo, SelectionForeColor = Secundario,
                Font = Fuente(9, FontStyle.Bold), Padding = new Padding(7, 0, 4, 0)
            },
            DefaultCellStyle = new DataGridViewCellStyle
            {
                Font = Fuente(9), ForeColor = Tinta, BackColor = Superficie, SelectionBackColor = VerdeClaro, SelectionForeColor = Tinta,
                Padding = new Padding(7, 0, 4, 0)
            }
        };
        foreach (var (titulo, peso) in columnas)
            tabla.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = titulo, FillWeight = peso, MinimumWidth = 42, SortMode = DataGridViewColumnSortMode.NotSortable
            });
        tabla.CellFormatting += (_, e) =>
        {
            if (e.Value is string texto && e.CellStyle is { } estilo)
            {
                if (texto == "Express") estilo.ForeColor = Advertencia;
                if (texto is "Entregado" or "En tránsito" or "Abierto") estilo.ForeColor = Verde;
                if (texto is "Cerrado" or "Aislamiento" or "Aislado") estilo.ForeColor = Advertencia;
            }
        };
        return tabla;
    }

    public static ComboBox Selector(IEnumerable<string> opciones, int ancho, string nombre)
    {
        var combo = new ComboBox
        {
            Width = ancho, DropDownStyle = ComboBoxStyle.DropDownList, Font = Fuente(10), AccessibleName = nombre,
            Margin = new Padding(0, 7, 10, 4), DropDownWidth = ancho + 30,
            BackColor = Superficie, ForeColor = Tinta, FlatStyle = FlatStyle.Flat
        };
        combo.Items.AddRange(opciones.Cast<object>().ToArray());
        if (combo.Items.Count > 0) combo.SelectedIndex = 0;
        return combo;
    }

    public static TextBox Campo(string nombre, int ancho)
    {
        return new TextBox
        {
            AccessibleName = nombre, Width = ancho, Font = Fuente(11), Margin = new Padding(0, 7, 8, 4),
            BackColor = Superficie, ForeColor = Tinta
        };
    }

    public static void Agregar(DataGridView tabla, object? referencia, params object?[] celdas)
    {
        int fila = tabla.Rows.Add(celdas);
        tabla.Rows[fila].Tag = referencia;
    }

    public static GraphicsPath Redondeado(RectangleF r, float radio)
    {
        var forma = new GraphicsPath();
        float d = radio * 2;
        forma.AddArc(r.Left, r.Top, d, d, 180, 90);
        forma.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        forma.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        forma.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        forma.CloseFigure();
        return forma;
    }
}
