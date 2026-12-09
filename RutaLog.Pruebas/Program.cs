  using RutaLog.Core;

Console.OutputEncoding = System.Text.Encoding.UTF8;

if (args is ["--benchmark", var destino])
{
    var reloj = System.Diagnostics.Stopwatch.StartNew();
    var medidas = BancoPruebas.Ejecutar();
    File.WriteAllText(destino, BancoPruebas.ComoCsv(medidas));
    Console.WriteLine($"{medidas.Length} mediciones escritas. Duración: {reloj.Elapsed.TotalSeconds:0.0} s.");
    return 0;
}

if (args is ["--trazas"])
{
    var red = RedLogistica.CrearDemo();
    var almacen = new Almacen(red.Nodos.Count, incluirDemo: true);
    var ruta = red.Dijkstra(0, 6);
    Console.WriteLine($"Dijkstra: {ruta.Distancia} km · {string.Join(" → ", ruta.Camino.Select(i => red.Nodos[i].Nombre))}");
    foreach (var paso in ruta.Traza)
        Console.WriteLine($"{red.Nodos[paso.Nodo].Nombre}|{paso.Distancia}|{(paso.Predecesor < 0 ? "—" : red.Nodos[paso.Predecesor].Nombre)}|{paso.Relajaciones}");
    foreach (string guia in new[] { "RL-1002", "RL-1001", "RL-1012", "ZZ-9999" })
    {
        var t = almacen.Trazar(guia);
        Console.WriteLine($"{guia}|{t.Hash}|{t.Cubeta}|{string.Join(" → ", t.Visitadas)}|{t.Encontrada}");
    }
    red.ActualizarTramo(0, 4, false);
    Console.WriteLine($"Cierre Almacén central–Hub Norte: {red.Dijkstra(0, 6).Distancia} km.");
    return 0;
}

int total = 0;
int fallos = 0;
Caso("HE01", "Montículo vacío: ver y extraer", () =>
{
    var m = new Monticulo<int>(Cmp);
    Cierto(!m.IntentarVer(out _) && !m.IntentarExtraer(out _));
});
Caso("HE02", "Actualizar, retirar y rechazar referencia caducada", () =>
{
    var m = new Monticulo<int>(Cmp);
    m.Agregar(8);
    var r = m.Agregar(12);
    var quitar = m.Agregar(6);
    m.Actualizar(r, 3);
    m.Quitar(quitar);
    Cierto(m.IntentarExtraer(out int valor) && valor == 3);
    Cierto(m.IntentarExtraer(out valor) && valor == 8);
    Rechaza<ArgumentException>(() => m.Quitar(quitar));
});
Caso("HE03", "100,000 elementos; extraer en orden y volver a usar", () =>
{
    var m = new Monticulo<int>(Cmp);
    var r = new Random(17);
    for (int i = 0; i < 100_000; i++) m.Agregar(r.Next(10_000));
    int ultimo = -1;
    for (int i = 0; i < 100_000; i++)
    {
        Cierto(m.IntentarExtraer(out int valor) && valor >= ultimo);
        ultimo = valor;
    }
    m.Agregar(2);
    Cierto(m.IntentarExtraer(out int final) && final == 2 && m.Count == 0);
});
Caso("PI01", "LIFO y lectura de pila vacía", () =>
{
    var pila = new Pila<int>();
    Cierto(!pila.IntentarDesapilar(out _));
    pila.Apilar(2);
    pila.Apilar(4);
    Cierto(pila.IntentarVer(out int actual) && actual == 4 && pila.Count == 2);
    Cierto(pila.IntentarDesapilar(out actual) && actual == 4);
    Cierto(pila.IntentarDesapilar(out actual) && actual == 2 && pila.Count == 0);
});
Caso("HA01", "Colisión, traza, duplicado y preservación de la cadena al borrar", () =>
{
    var tabla = new TablaHash<int>();
    var grupo = Enumerable.Range(0, 100).Select(i => $"RL-{i:0000}")
        .GroupBy(g => TablaHash<int>.Dispersar(g) % 16u).First(g => g.Count() >= 3).Take(3).ToArray();
    for (int i = 0; i < 3; i++) Cierto(tabla.Agregar(grupo[i], i));
    Cierto(!tabla.Agregar(grupo[0], 99));
    Cierto(tabla.Trazar(grupo[0]).Visitadas.SequenceEqual(grupo.Reverse()));
    Cierto(tabla.Quitar(grupo[1]) && tabla.Buscar(grupo[0], out int v) && v == 0);
    Cierto(!tabla.Buscar(grupo[1], out _) && tabla.Buscar(grupo[2], out v) && v == 2);
});
Caso("HA02", "100,000 guías; expansión, recuperación, contracción y ausente", () =>
{
    var tabla = new TablaHash<int>();
    for (int i = 0; i < 100_000; i++) Cierto(tabla.Agregar($"G-{i}", i));
    Cierto(tabla.Carga <= .75);
    for (int i = 0; i < 100_000; i++) Cierto(tabla.Buscar($"G-{i}", out int v) && v == i);
    for (int i = 0; i < 100_000; i++) Cierto(tabla.Quitar($"G-{i}"));
    Cierto(tabla.Count == 0 && tabla.Capacidad == 16 && !tabla.Buscar("G-0", out _));
});
Caso("DI01", "Camino de 11 km y traza con costos no decrecientes", () =>
{
    var resultado = RedLogistica.CrearDemo().Dijkstra(0, 6);
    Cierto(resultado.Distancia == 11 && resultado.Camino.SequenceEqual([0, 1, 4, 6]));
    Cierto(resultado.Traza.Select(p => p.Distancia).SequenceEqual(resultado.Traza.Select(p => p.Distancia).Order()));
    Cierto(resultado.Traza[^1].Predecesor == 4);
});
Caso("DI02", "Tramo cerrado altera la solución y se puede reabrir", () =>
{
    var red = RedLogistica.CrearDemo();
    red.ActualizarTramo(0, 4, false);
    Cierto(red.Dijkstra(0, 6).Distancia == 13);
    red.ActualizarTramo(0, 4, true);
    Cierto(red.Dijkstra(0, 6).Distancia == 11);
});
Caso("DI03", "Destino aislado y origen igual a destino", () =>
{
    var red = RedLogistica.CrearDemo();
    Cierto(red.Dijkstra(0, 8).Distancia == 14);
    red.CambiarAislamiento(8, true);
    Cierto(red.Dijkstra(0, 8) is { Distancia: null, Camino.Length: 0 });
    Cierto(red.Dijkstra(8, 0).Distancia is null);
    red.CambiarAislamiento(8, false);
    Cierto(red.Dijkstra(0, 8).Distancia == 14);
    var local = red.Dijkstra(2, 2);
    Cierto(local.Distancia == 0 && local.Camino.SequenceEqual([2]));
});
Caso("DI04", "Peso cero permitido; peso negativo y nodos fuera de red rechazados", () =>
{
    var red = new RedLogistica([new("A", "", 0, 0), new("B", "", 1, 1)]);
    Rechaza<ArgumentException>(() => red.AgregarTramo(0, 1, -2));
    red.AgregarTramo(0, 1, 0);
    Cierto(red.Dijkstra(1, 0).Distancia == 0);
    Rechaza<ArgumentOutOfRangeException>(() => red.Dijkstra(0, 2));
});
Caso("DI05", "20,000 nodos: reconstrucción recursiva y distancias superiores a int", () =>
{
    const int n = 20_000;
    var red = new RedLogistica(Enumerable.Repeat(new NodoLogistico("", "", 0, 0), n));
    for (int i = 1; i < n; i++) red.AgregarTramo(i - 1, i, 1_000_000);
    var r = red.Dijkstra(0, n - 1, false);
    Cierto(r.Distancia == (n - 1) * 1_000_000L && r.Camino.SequenceEqual(Enumerable.Range(0, n)) && r.Traza.Length == 0);
});
Caso("DI06", "Aislar un vértice intermedio conserva sus tramos y cierres al quitar el aislamiento", () =>
{
    var red = RedLogistica.CrearDemo();
    red.ActualizarTramo(0, 4, false);
    int nuevo = red.AgregarNodo(new NodoLogistico("Nuevo hub", "Acopio", .5f, .5f));
    red.AgregarTramo(0, nuevo, 1);
    red.AgregarTramo(nuevo, 6, 1);
    Cierto(nuevo == 9 && red.Dijkstra(0, 6).Camino.SequenceEqual([0, nuevo, 6]));
    red.CambiarAislamiento(nuevo, true);
    Cierto(red.Dijkstra(0, 6).Distancia == 13 && red.Tramos[^1].Activo);
    red.CambiarAislamiento(6, true);
    red.CambiarAislamiento(nuevo, false);
    Cierto(red.Dijkstra(0, 6).Distancia is null);
    red.CambiarAislamiento(6, false);
    Cierto(red.Dijkstra(0, 6).Distancia == 2 && !red.Tramos[0].Activo);
    Rechaza<ArgumentException>(() => red.AgregarTramo(6, nuevo, 3));
    Rechaza<ArgumentException>(() => red.AgregarTramo(nuevo, nuevo, 3));
});
Caso("DI07", "Reinicio conserva vértices, tramos, aislamiento y referencias de envíos", () =>
{
    string carpeta = Path.Combine(Path.GetTempPath(), "rutalog-" + Guid.NewGuid().ToString("N"));
    try
    {
        string ruta = Path.Combine(carpeta, "red.json");
        var disco = new ArchivoAlmacen(Path.Combine(carpeta, "almacen.json"));
        var red = RedLogistica.Abrir(ruta);
        var almacen = new Almacen(red, disco, incluirDemo: true);
        int nuevo = red.AgregarNodo(new NodoLogistico("Punto nuevo", "Entrega", .5f, .5f, Aislado: true));
        Rechaza<ArgumentException>(() => red.AgregarNodo(new NodoLogistico(" punto NUEVO ", "Entrega", 0, 0)));
        red.AgregarTramo(0, nuevo, 3);
        red.ActualizarTramo(0, 5, false);
        var datos = Datos("RL-1150", 10);
        almacen.Registrar(datos with { Pedido = datos.Pedido with { Destino = nuevo } });

        var reiniciada = RedLogistica.Abrir(ruta);
        var recuperado = new Almacen(reiniciada, disco);
        Cierto(recuperado.Buscar("RL-1012")?.Datos.Pedido.Destino == 8);
        Cierto(recuperado.Buscar("RL-1150")?.Datos.Pedido.Destino == nuevo);
        Cierto(reiniciada.Nodos[nuevo].Aislado && reiniciada.Dijkstra(0, nuevo).Distancia is null);
        Cierto(reiniciada.Tramos[0] is { Km: 5, Activo: false });
        reiniciada.CambiarAislamiento(nuevo, false);
        Cierto(RedLogistica.Abrir(ruta).Dijkstra(0, nuevo).Distancia == 3);
    }
    finally { if (Directory.Exists(carpeta)) Directory.Delete(carpeta, recursive: true); }
});
Caso("DI08", "Menor distancia primero y menos tramos en caso de empate", () =>
{
    var red = new RedLogistica(Enumerable.Range(0, 6).Select(i => new NodoLogistico($"Punto {i}", "", 0, 0)));
    red.AgregarTramo(0, 1, 1);
    red.AgregarTramo(1, 2, 1);
    red.AgregarTramo(2, 5, 8);
    red.AgregarTramo(0, 3, 7);
    red.AgregarTramo(3, 5, 3);
    red.AgregarTramo(0, 4, 0);
    red.AgregarTramo(0, 5, 11);
    Cierto(red.Dijkstra(0, 5) is { Distancia: 10 } ruta && ruta.Camino.SequenceEqual([0, 3, 5]));
    red.ActualizarTramo(6, 10, true);
    Cierto(red.Dijkstra(0, 5) is { Distancia: 10 } directa && directa.Camino.SequenceEqual([0, 5]));
});
Caso("OR01", "QuickSort y MergeSort contra referencia en entradas ordenadas, inversas, repetidas y aleatorias", () =>
{
    var r = new Random(81);
    foreach (var entrada in new[] { Array.Empty<int>(), [1], Enumerable.Range(0, 20_000).ToArray(),
        Enumerable.Range(0, 20_000).Reverse().ToArray(), Enumerable.Repeat(7, 20_000).ToArray(),
        Enumerable.Range(0, 100_000).Select(_ => r.Next(2_000)).ToArray() })
    {
        var esperado = entrada.Order().ToArray();
        var a = (int[])entrada.Clone();
        var b = (int[])entrada.Clone();
        Ordenacion.QuickSort(a, Cmp);
        Ordenacion.MergeSort(b, Cmp);
        Cierto(a.SequenceEqual(esperado) && b.SequenceEqual(esperado));
    }
});
Caso("OR02", "Separación de peso, CP y urgencia con desempate por turno", () =>
{
    var a = Nuevo("RL-001", 2, cp: "01230");
    a.Registrar(Datos("RL-002", 1, Urgencia.Express, "01000"));
    a.Registrar(Datos("RL-003", 1, cp: "00100"));
    foreach (var (criterio, primero) in new[] { (CriterioOrden.Peso, "RL-002"), (CriterioOrden.CodigoPostal, "RL-003"), (CriterioOrden.Urgencia, "RL-002") })
    {
        var lote = a.Envios.ToArray();
        Ordenacion.QuickSort(lote, Ordenacion.Comparador(criterio));
        Cierto(lote[0].Guia == primero);
    }
});
Caso("AL01", "Express primero; FIFO con empate y registro normalizado", () =>
{
    var a = Nuevo(" rl-001 ", 10);
    a.Registrar(Datos("RL-002", 10, Urgencia.Express));
    a.Registrar(Datos("RL-003", 10, Urgencia.Express));
    Cierto(a.Buscar("rl-001")?.Guia == "RL-001");
    Cierto(a.Despachar("VH-01").Guia == "RL-002");
    Cierto(a.Despachar("VH-01").Guia == "RL-003");
    Cierto(a.Proximo?.Guia == "RL-001");
});
Caso("AL02", "Capacidad insuficiente conserva cola, catálogo y carga", () =>
{
    var a = Nuevo("RL-001", 121);
    Rechaza<InvalidOperationException>(() => a.Despachar("VH-01"));
    Cierto(a.Pendientes == 1 && a.Proximo?.Guia == "RL-001" && a.Vehiculos.First().Carga == 0);
    Cierto(a.Despachar("VH-02").Unidad == "VH-02");
});
Caso("AL03", "Edición vuelve a priorizar; baja elimina y deshacer recupera", () =>
{
    var a = Nuevo("RL-001", 3);
    a.Registrar(Datos("RL-002", 5));
    a.Editar("RL-002", Datos("RL-002", 5, Urgencia.Express));
    Cierto(a.Proximo?.Guia == "RL-002");
    a.Eliminar("RL-002");
    Cierto(a.Buscar("RL-002") is null && a.Proximo?.Guia == "RL-001");
    Cierto(a.Deshacer() && a.Buscar("RL-002") is not null && a.Proximo?.Guia == "RL-002");
    Cierto(a.Deshacer() && a.Proximo?.Guia == "RL-001");
});
Caso("AL04", "Despacho, entrega y reversión actualizan masa y estado", () =>
{
    var a = Nuevo("RL-001", 37);
    a.Despachar("VH-01");
    Cierto(a.Pendientes == 0 && a.Vehiculos.First().Carga == 37);
    a.Entregar("RL-001");
    Cierto(a.Buscar("RL-001")?.Estado == EstadoEnvio.Entregado && a.Vehiculos.First().Carga == 0);
    Cierto(a.Deshacer() && a.Buscar("RL-001")?.Estado == EstadoEnvio.EnTransito && a.Vehiculos.First().Carga == 37);
    Cierto(a.Deshacer() && a.Pendientes == 1 && a.Vehiculos.First().Carga == 0);
    Cierto(a.Deshacer() && a.Count == 0 && !a.Deshacer() && a.Eventos.Count() == 6);
});
Caso("AL05", "Validación de guía duplicada, CP, peso y cola vacía", () =>
{
    var a = new Almacen(9);
    Rechaza<InvalidOperationException>(() => a.Despachar("VH-01"));
    Rechaza<ArgumentException>(() => a.Registrar(Datos("A", 1)));
    Rechaza<ArgumentException>(() => a.Registrar(Datos("RL-001", 1, cp: "1234")));
    Rechaza<ArgumentException>(() => a.Registrar(Datos("RL-001", 0)));
    a.Registrar(Datos("RL-001", 5));
    Rechaza<InvalidOperationException>(() => a.Registrar(Datos("rl-001", 7)));
    Cierto(a.Count == 1);
});
Caso("AL06", "Reinicio recupera índice, cola, carga, bitácora y pila", () =>
{
    string carpeta = Path.Combine(Path.GetTempPath(), "rutalog-" + Guid.NewGuid().ToString("N"));
    try
    {
        var disco = new ArchivoAlmacen(Path.Combine(carpeta, "almacen.json"));
        var a = new Almacen(9, disco);
        a.Registrar(Datos("RL-001", 10));
        a.Despachar("VH-02");
        var reiniciado = new Almacen(9, disco);
        Cierto(reiniciado.Eventos.Count() == 2 && reiniciado.Vehiculos.ElementAt(1).Carga == 10);
        Cierto(reiniciado.Deshacer() && reiniciado.Proximo?.Guia == "RL-001");
        Cierto(new Almacen(9, disco).Vehiculos.ElementAt(1).Carga == 0);
    }
    finally { if (Directory.Exists(carpeta)) Directory.Delete(carpeta, recursive: true); }
});
Caso("AL07", "Error al guardar revierte tanto un despacho como un deshacer", () =>
{
    var disco = new DiscoSimulado();
    var a = new Almacen(9, disco);
    a.Registrar(Datos("RL-001", 10));
    disco.Fallar = true;
    Rechaza<IOException>(() => a.Despachar("VH-01"));
    Cierto(a.Pendientes == 1 && a.Vehiculos.First().Carga == 0 && a.Eventos.Count() == 1);
    Rechaza<IOException>(() => a.Deshacer());
    Cierto(a.Pendientes == 1 && a.UltimaAccion == "Registro · RL-001");
    disco.Fallar = false;
    Cierto(a.Deshacer() && a.Count == 0);
});

Caso("AL08", "Despacho por guía mantiene la cabecera global y se puede deshacer", () =>
{
    var a = Nuevo("RL-001", 3);
    a.Registrar(Datos("RL-002", 5, Urgencia.Express));
    Cierto(a.Proximo?.Guia == "RL-002");
    var seleccionado = a.Despachar("VH-01", "RL-001");
    Cierto(seleccionado.Guia == "RL-001" && seleccionado.Estado == EstadoEnvio.EnTransito);
    Cierto(a.Proximo?.Guia == "RL-002" && a.Vehiculos.First().Carga == 3);
    Rechaza<InvalidOperationException>(() => a.Despachar("VH-01", "RL-001"));
    Cierto(a.Deshacer() && a.Pendientes == 2 && a.Vehiculos.First().Carga == 0);
    Cierto(a.Despachar("VH-01").Guia == "RL-002");
});

Caso("VI01", "El viaje toma carga del origen y de las paradas, con unidad local y capacidad válida", () =>
{
    var red = RedLogistica.CrearDemo();
    var almacen = new Almacen(red);
    var datos = Datos("RL-001", 24);
    almacen.Registrar(datos);
    almacen.Registrar(datos with { Guia = "RL-002", Peso = 40, Pedido = datos.Pedido with { Destino = 1 } });
    almacen.Registrar(datos with { Guia = "RL-003", Peso = 100, Pedido = datos.Pedido with { Destino = 4 } });
    almacen.Registrar(datos with { Guia = "RL-004", Pedido = datos.Pedido with { Destino = 5 } });
    almacen.Registrar(datos with { Guia = "RL-005", Pedido = datos.Pedido with { Origen = 2 } });
    almacen.ReasignarUnidad("VH-02", 2);
    Cierto(almacen.PaquetesParaViaje(0).Count() == 4);
    var ruta = red.Dijkstra(0, 6, capturarTraza: false);
    Cierto(almacen.PaquetesParaViaje(0, ruta.Camino).Select(e => e.Guia).Order()
        .SequenceEqual(["RL-001", "RL-002", "RL-003"]));
    Rechaza<InvalidOperationException>(() => almacen.IniciarViaje("VH-02", red, 0, 6, ["RL-001"]));
    Rechaza<InvalidOperationException>(() => almacen.IniciarViaje("VH-01", red, 0, 6, ["RL-001", "RL-003"]));
    Rechaza<InvalidOperationException>(() => almacen.IniciarViaje("VH-01", red, 0, 6, ["RL-002", "RL-004"]));
    red.CambiarAislamiento(1, true);
    Rechaza<InvalidOperationException>(() => almacen.IniciarViaje("VH-01", red, 0, 6, ["RL-001", "RL-002"]));
    red.CambiarAislamiento(1, false);
    Cierto(almacen.Pendientes == 5 && almacen.Vehiculos.First().Disponible);

    almacen.IniciarViaje("VH-01", red, 0, 6, ["RL-001", "RL-002"]);
    Cierto(almacen.Pendientes == 3 && almacen.Vehiculos.First() is { Disponible: false, SiguienteParada: 1, Carga: 64 });
    Rechaza<InvalidOperationException>(() => almacen.ReasignarUnidad("VH-01", 2));
    Rechaza<InvalidOperationException>(() => almacen.Entregar("RL-002"));
    Cierto(almacen.ConfirmarLlegada("VH-01") == 1);
    Rechaza<InvalidOperationException>(() => almacen.ConfirmarLlegada("VH-01"));
    almacen.Entregar("RL-002");
    Cierto(almacen.Vehiculos.First().SiguienteParada == 6);
    Cierto(almacen.ConfirmarLlegada("VH-01") == 6);
    almacen.Entregar("RL-001");
    Cierto(almacen.Vehiculos.First() is { Disponible: true, Nodo: 6, Carga: 0 });
    Cierto(almacen.Deshacer() && almacen.Vehiculos.First() is { Disponible: false, Nodo: 6, Carga: 24 });
});
Caso("VI02", "La ubicación, el avance y la salida de varias guías sobreviven al reinicio y se revierten juntos", () =>
{
    string carpeta = Path.Combine(Path.GetTempPath(), "rutalog-" + Guid.NewGuid().ToString("N"));
    try
    {
        var red = RedLogistica.CrearDemo();
        var archivo = new ArchivoAlmacen(Path.Combine(carpeta, "almacen.json"));
        var almacen = new Almacen(red, archivo);
        var datos = Datos("RL-001", 20);
        datos = datos with { Pedido = datos.Pedido with { Destino = 4 } };
        almacen.Registrar(datos);
        almacen.Registrar(datos with { Guia = "RL-002" });
        almacen.ReasignarUnidad("VH-02", 3);
        var ruta = almacen.IniciarViaje("VH-01", red, 0, 6, ["RL-001", "RL-002"]);
        Cierto(ruta.Distancia == 7 && ruta.Camino.SequenceEqual([0, 1, 4]));
        Cierto(almacen.Vehiculos.First() is { SiguienteParada: 4, UltimaEntrega: 4 });
        Cierto(almacen.ConfirmarLlegada("VH-01") == 4);

        var reiniciado = new Almacen(red, archivo);
        Cierto(reiniciado.Vehiculos.First() is { Nodo: 4, SiguienteParada: null, Carga: 40 });
        Cierto(reiniciado.Vehiculos.ElementAt(1) is { Disponible: true, Nodo: 3 });
        reiniciado.Entregar("RL-001");
        Cierto(reiniciado.Vehiculos.First() is { Disponible: false, Nodo: 4, Carga: 20 });
        reiniciado.Entregar("RL-002");
        Cierto(new Almacen(red, archivo).Vehiculos.First() is { Disponible: true, Nodo: 4, Carga: 0 });
        Rechaza<InvalidOperationException>(() => reiniciado.ConfirmarLlegada("VH-01"));
        Cierto(reiniciado.Deshacer() && reiniciado.Vehiculos.First() is { Disponible: false, Nodo: 4, Carga: 20 });
        Cierto(reiniciado.Deshacer() && reiniciado.Vehiculos.First() is { Disponible: false, Nodo: 4, Carga: 40 });
        Cierto(reiniciado.Deshacer() && reiniciado.Vehiculos.First() is { Nodo: 0, SiguienteParada: 4, Carga: 40 });
        Cierto(reiniciado.Deshacer() && reiniciado.Pendientes == 2 && reiniciado.Vehiculos.First().Disponible);
        Cierto(new Almacen(red, archivo).Vehiculos.ElementAt(1).Nodo == 3);
    }
    finally { if (Directory.Exists(carpeta)) Directory.Delete(carpeta, recursive: true); }
});
Caso("VI03", "Una falla de persistencia revierte toda la carga de un viaje", () =>
{
    var disco = new DiscoSimulado();
    var red = RedLogistica.CrearDemo();
    var almacen = new Almacen(red, disco);
    almacen.Registrar(Datos("RL-001", 20));
    almacen.Registrar(Datos("RL-002", 20));
    disco.Fallar = true;
    Rechaza<IOException>(() => almacen.IniciarViaje("VH-01", red, 0, 6, ["RL-001", "RL-002"]));
    Cierto(almacen.Pendientes == 2 && almacen.Vehiculos.First() is { Disponible: true, Carga: 0 } && almacen.Eventos.Count() == 2);
});
Caso("VI04", "Una flota guardada antes de incorporar ubicaciones conserva su carga pendiente", () =>
{
    var disco = new DiscoSimulado();
    var datos = Datos("RL-001", 20);
    disco.Guardar(new Instantanea(2,
        [new Envio(datos with { Pedido = datos.Pedido with { Origen = 2 } }, 1, EstadoEnvio.EnTransito, "VH-01")], [], []));
    var almacen = new Almacen(9, disco);
    Cierto(almacen.Vehiculos.First() is { Nodo: 2, Disponible: false, Carga: 20 });
    almacen.Entregar("RL-001");
    Cierto(almacen.Vehiculos.First() is { Nodo: 6, Disponible: true, Carga: 0 });
});

Caso("VI05", "Un viaje guardado con el recorrido completo omite las paradas sin carga", () =>
{
    var disco = new DiscoSimulado();
    var datos = Datos("RL-001", 20);
    datos = datos with { Pedido = datos.Pedido with { Destino = 4 } };
    PosicionUnidad[] posiciones = [new(0, [0, 1, 4, 6]), new(0), new(0)];
    disco.Guardar(new Instantanea(2, [new Envio(datos, 1, EstadoEnvio.EnTransito, "VH-01")], [], [], posiciones));
    var almacen = new Almacen(9, disco);
    Cierto(almacen.Vehiculos.First() is { SiguienteParada: 4, UltimaEntrega: 4 });
    Cierto(almacen.ConfirmarLlegada("VH-01") == 4);
    almacen.Entregar("RL-001");
    Cierto(almacen.Vehiculos.First() is { Disponible: true, Nodo: 4 });
});

Console.WriteLine($"Resultado: {total - fallos}/{total} aprobadas.");
return fallos == 0 ? 0 : 1;

void Caso(string id, string nombre, Action prueba)
{
    total++;
    try { prueba(); Console.WriteLine($"OK {id} | {nombre}"); }
    catch (Exception error) { fallos++; Console.WriteLine($"ERROR {id} | {nombre} | {error.Message}"); }
}
static int Cmp(int a, int b) => a.CompareTo(b);
static void Cierto(bool condicion)
{
    if (!condicion) throw new InvalidOperationException("El resultado difiere de lo esperado.");
}
static void Rechaza<T>(Action accion) where T : Exception
{
    try { accion(); }
    catch (T) { return; }
    throw new InvalidOperationException($"Se esperaba {typeof(T).Name}.");
}
static DatosEnvio Datos(string guia, decimal peso, Urgencia urgencia = Urgencia.Estandar, string cp = "01000") =>
    new(guia, new Cliente("Cliente de prueba"), new Pedido(cp, 0, 6, urgencia), peso);
static Almacen Nuevo(string guia, decimal peso, string cp = "01000")
{
    var a = new Almacen(9);
    a.Registrar(Datos(guia, peso, cp: cp));
    return a;
}

sealed class DiscoSimulado : IAlmacenEstado
{
    public bool Fallar { get; set; }
    private Instantanea? estado;
    public Instantanea? Leer() => estado;
    public void Guardar(Instantanea nuevo)
    {
        if (Fallar) throw new IOException("Fallo de escritura simulado.");
        estado = nuevo;
    }
}
