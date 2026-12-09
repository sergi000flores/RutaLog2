using RutaLog.Core;

namespace RutaLog.WinForms;

internal sealed class EditorEnvio : Form
{
    private readonly TextBox guia = Vista.Campo("Número de guía", 210);
    private readonly TextBox cliente = Vista.Campo("Cliente", 270);
    private readonly TextBox cp = Vista.Campo("Código postal", 120);
    private readonly ComboBox urgencia = Vista.Selector(["Estándar", "Express"], 170, "Urgencia");
    private readonly ComboBox origen;
    private readonly ComboBox destino;
    private readonly NumericUpDown peso = new()
    {
        Minimum = .01m, Maximum = 1200, DecimalPlaces = 2, Value = 1,
        Width = 140, Increment = .50m, Font = Vista.Fuente(11), AccessibleName = "Peso en kilogramos"
    };
    private readonly Label mensaje = Vista.Etiqueta("", 9, false, Vista.Advertencia);

    public EditorEnvio(RedLogistica red, Envio? envio, Action<DatosEnvio> guardar)
    {
        Text = envio is null ? "Registrar envío" : $"Editar {envio.Guia}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(550, 422);
        BackColor = Vista.Superficie;
        Padding = new Padding(24);
        var nodos = red.Nodos.Select(n => n.Nombre).ToArray();
        origen = Vista.Selector(nodos, 220, "Origen");
        destino = Vista.Selector(nodos, 220, "Destino");
        destino.SelectedIndex = Math.Min(6, nodos.Length - 1);
        guia.CharacterCasing = CharacterCasing.Upper;
        guia.MaxLength = 24;
        cliente.MaxLength = 100;
        cp.MaxLength = 5;

        var layout = Vista.Columna((SizeType.Absolute, 42), (SizeType.Absolute, 62), (SizeType.Absolute, 62),
            (SizeType.Absolute, 62), (SizeType.Absolute, 62), (SizeType.Percent, 100), (SizeType.Absolute, 42));
        Controls.Add(layout);
        layout.Controls.Add(Vista.Etiqueta(Text, 20, true), 0, 0);
        Fila(layout, 1, "Guía", guia, "Cliente", cliente);
        Fila(layout, 2, "Código postal", cp, "Peso (kg)", peso);
        Fila(layout, 3, "Origen", origen, "Destino", destino);
        Fila(layout, 4, "Urgencia", urgencia, null, null);
        layout.Controls.Add(mensaje, 0, 5);
        var botones = Vista.Barra();
        botones.FlowDirection = FlowDirection.RightToLeft;
        var aceptar = Vista.Boton("Guardar envío", () =>
        {
            try
            {
                guardar(new DatosEnvio(guia.Text, new Cliente(cliente.Text),
                    new Pedido(cp.Text, origen.SelectedIndex, destino.SelectedIndex, (Urgencia)urgencia.SelectedIndex), peso.Value));
                DialogResult = DialogResult.OK;
            }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                mensaje.Text = error.Message;
            }
        }, true);
        var cancelar = Vista.Boton("Cancelar", () => DialogResult = DialogResult.Cancel);
        botones.Controls.AddRange([aceptar, cancelar]);
        layout.Controls.Add(botones, 0, 6);
        AcceptButton = aceptar;
        CancelButton = cancelar;

        if (envio is not null)
        {
            guia.Text = envio.Guia;
            guia.ReadOnly = true;
            cliente.Text = envio.Datos.Cliente.Nombre;
            cp.Text = envio.Datos.Pedido.CodigoPostal;
            peso.Value = envio.Datos.Peso;
            origen.SelectedIndex = envio.Datos.Pedido.Origen;
            destino.SelectedIndex = envio.Datos.Pedido.Destino;
            urgencia.SelectedIndex = (int)envio.Datos.Pedido.Urgencia;
            ActiveControl = cliente;
        }
    }

    private static void Fila(TableLayoutPanel layout, int fila, string izquierda, Control campo, string? derecha, Control? segundo)
    {
        var columnas = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        columnas.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        columnas.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        columnas.Controls.Add(Grupo(izquierda, campo), 0, 0);
        if (derecha is not null && segundo is not null) columnas.Controls.Add(Grupo(derecha, segundo), 1, 0);
        layout.Controls.Add(columnas, 0, fila);
    }

    private static Control Grupo(string texto, Control campo)
    {
        var columna = Vista.Columna((SizeType.Absolute, 20), (SizeType.Percent, 100));
        columna.Margin = new Padding(0, 0, 12, 3);
        columna.Controls.Add(Vista.Etiqueta(texto, 9, true, Vista.Secundario), 0, 0);
        campo.Dock = DockStyle.Top;
        campo.Margin = new Padding(0);
        columna.Controls.Add(campo, 0, 1);
        return columna;
    }
}
