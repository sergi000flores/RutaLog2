using System.Drawing.Drawing2D;
using RutaLog.Core;

namespace RutaLog.WinForms;

internal sealed class MapaRed : Control
{
    private readonly RedLogistica red;
    public int[] Camino { get; set; } = [];
    public int? VerticeSeleccionado { get; set; }
    public event Action<int>? VerticePulsado;

    public MapaRed(RedLogistica red)
    {
        this.red = red;
        Dock = DockStyle.Fill;
        BackColor = Vista.Fondo;
        DoubleBuffered = true;
        ResizeRedraw = true;
        AccessibleName = "Mapa de la red con ruta resaltada";
    }

    private PointF Posicion(NodoLogistico nodo) => new(20 + nodo.X * (Width - 40), 20 + nodo.Y * (Height - 46));

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left || VerticePulsado is null) return;
        int? cercano = null;
        float limite = 13 * 13;
        for (int id = 0; id < red.Nodos.Count; id++)
        {
            var punto = Posicion(red.Nodos[id]);
            float dx = punto.X - e.X;
            float dy = punto.Y - e.Y;
            float distancia = dx * dx + dy * dy;
            if (distancia >= limite) continue;
            cercano = id;
            limite = distancia;
        }
        if (cercano is { } seleccionado) VerticePulsado(seleccionado);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width < 100 || Height < 100) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        using var rejilla = new SolidBrush(Vista.Borde);
        for (int x = 12; x < Width; x += 17)
            for (int y = 12; y < Height; y += 17)
                g.FillEllipse(rejilla, x, y, 1.7f, 1.7f);

        var puntos = red.Nodos.Select(Posicion).ToArray();
        var ruta = new HashSet<(int, int)>();
        for (int i = 1; i < Camino.Length; i++) ruta.Add((Math.Min(Camino[i - 1], Camino[i]), Math.Max(Camino[i - 1], Camino[i])));
        using var normal = new Pen(Vista.CafeLinea, 2);
        using var incidente = new Pen(Vista.Cafe, 3);
        using var cerrado = new Pen(Vista.Advertencia, 2) { DashStyle = DashStyle.Dash };
        using var porAislamiento = new Pen(Vista.Advertencia, 2) { DashStyle = DashStyle.Dot };
        using var seleccionado = new Pen(Vista.Verde, 4) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var capa = new SolidBrush(Vista.Superficie);
        using var tinta = new SolidBrush(Vista.Tinta);
        using var verde = new SolidBrush(Vista.Verde);
        using var cafe = new SolidBrush(Vista.Cafe);
        using var aislado = new SolidBrush(Vista.Advertencia);
        using var seleccionVertice = new Pen(Vista.Verde, 2);
        using var nodos = Vista.Fuente(8, FontStyle.Bold);
        using var pesos = Vista.Fuente(8);
        using var formato = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        var ocupados = puntos.Select(p => new RectangleF(p.X - 11, p.Y - 11, 22, 22)).ToList();
        foreach (var tramo in red.Tramos)
        {
            var a = puntos[tramo.A];
            var b = puntos[tramo.B];
            bool resaltado = ruta.Contains((Math.Min(tramo.A, tramo.B), Math.Max(tramo.A, tramo.B)));
            Pen estilo = normal;
            if (resaltado) estilo = seleccionado;
            else if (!tramo.Activo) estilo = cerrado;
            else if (red.TieneExtremoAislado(tramo)) estilo = porAislamiento;
            else if (tramo.A == VerticeSeleccionado || tramo.B == VerticeSeleccionado) estilo = incidente;
            g.DrawLine(estilo, a, b);
        }
        foreach (var tramo in red.Tramos)
        {
            var a = puntos[tramo.A];
            var b = puntos[tramo.B];
            var punto = new PointF((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            string texto = tramo.Km.ToString();
            SizeF medida = g.MeasureString(texto, pesos);
            var espacio = new RectangleF(punto.X - medida.Width / 2 - 3, punto.Y - medida.Height / 2 - 1,
                medida.Width + 6, medida.Height + 2);
            ocupados.Add(espacio);
            using var borde = Vista.Redondeado(espacio, 4);
            g.FillPath(capa, borde);
            g.DrawString(texto, pesos, tinta, punto.X - medida.Width / 2, punto.Y - medida.Height / 2);
        }
        for (int i = 0; i < puntos.Length; i++)
        {
            var punto = puntos[i];
            var nodo = red.Nodos[i];
            var relleno = nodo.Aislado ? aislado : Camino.Contains(i) ? verde : cafe;
            g.FillEllipse(capa, punto.X - 9, punto.Y - 9, 18, 18);
            g.FillEllipse(relleno, punto.X - 6, punto.Y - 6, 12, 12);
            if (i == VerticeSeleccionado) g.DrawEllipse(seleccionVertice, punto.X - 10, punto.Y - 10, 20, 20);
            var medida = g.MeasureString(nodo.Nombre, nodos);
            var espacio = PosicionEtiqueta(punto, medida, ocupados);
            ocupados.Add(espacio);
            using var fondo = Vista.Redondeado(espacio, 4);
            g.FillPath(capa, fondo);
            g.DrawString(nodo.Nombre, nodos, tinta, espacio, formato);
        }
    }

    private RectangleF PosicionEtiqueta(PointF punto, SizeF medida, List<RectangleF> ocupados)
    {
        float ancho = Math.Min(medida.Width + 3, Width - 4);
        float alto = medida.Height + 1;
        PointF[] opciones =
        [
            new(punto.X - ancho / 2, punto.Y + 12),
            new(punto.X - ancho / 2, punto.Y - alto - 12),
            new(punto.X + 12, punto.Y - alto / 2),
            new(punto.X - ancho - 12, punto.Y - alto / 2)
        ];
        RectangleF mejor = default;
        float solapamiento = float.PositiveInfinity;
        foreach (var opcion in opciones)
        {
            var espacio = new RectangleF(Math.Clamp(opcion.X, 2, Width - ancho - 2),
                Math.Clamp(opcion.Y, 2, Math.Max(2, Height - alto - 2)), ancho, alto);
            float area = 0;
            foreach (var ocupado in ocupados)
            {
                var comun = RectangleF.Intersect(espacio, ocupado);
                area += comun.Width * comun.Height;
            }
            if (area >= solapamiento) continue;
            if (area == 0) return espacio;
            mejor = espacio;
            solapamiento = area;
        }
        return mejor;
    }
}
