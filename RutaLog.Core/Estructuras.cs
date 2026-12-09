namespace RutaLog.Core;

/// <summary>Montículo mínimo con referencias actualizables. Cada intercambio mantiene el índice de ambas entradas.</summary>
public sealed class Monticulo<T>(Comparison<T> comparar)
{
    public sealed class Referencia
    {
        internal Referencia(T valor, int indice) { Valor = valor; Indice = indice; }
        public T Valor { get; internal set; }
        internal int Indice { get; set; }
    }

    private Referencia?[] datos = new Referencia?[8];
    public int Count { get; private set; }

    public Referencia Agregar(T valor)
    {
        if (Count == datos.Length) Array.Resize(ref datos, checked(datos.Length * 2));
        var entrada = new Referencia(valor, Count);
        datos[Count++] = entrada;
        Subir(entrada.Indice);
        return entrada;
    }

    public bool IntentarVer(out T valor)
    {
        valor = Count == 0 ? default! : datos[0]!.Valor;
        return Count != 0;
    }

    public bool IntentarExtraer(out T valor)
    {
        if (!IntentarVer(out valor)) return false;
        Quitar(datos[0]!);
        return true;
    }

    public void Actualizar(Referencia entrada, T valor)
    {
        int indice = Validar(entrada);
        entrada.Valor = valor;
        Restaurar(indice);
    }

    public void Quitar(Referencia entrada)
    {
        int indice = Validar(entrada);
        int ultimo = --Count;
        entrada.Indice = -1;
        if (indice != ultimo)
        {
            datos[indice] = datos[ultimo];
            datos[indice]!.Indice = indice;
        }
        datos[ultimo] = null;
        if (indice < Count) Restaurar(indice);
        if (datos.Length > 8 && Count <= datos.Length / 4) Array.Resize(ref datos, datos.Length / 2);
    }

    private int Validar(Referencia entrada)
    {
        int i = entrada.Indice;
        if (i < 0 || i >= Count || !ReferenceEquals(entrada, datos[i]))
            throw new ArgumentException("La referencia ya no pertenece a este montículo.", nameof(entrada));
        return i;
    }

    private void Restaurar(int i)
    {
        if (i > 0 && Menor(i, (i - 1) / 2)) Subir(i);
        else Bajar(i);
    }

    private bool Menor(int i, int j) => comparar(datos[i]!.Valor, datos[j]!.Valor) < 0;

    private void Intercambiar(int i, int j)
    {
        (datos[i], datos[j]) = (datos[j], datos[i]);
        datos[i]!.Indice = i;
        datos[j]!.Indice = j;
    }

    private void Subir(int i)
    {
        while (i > 0)
        {
            int padre = (i - 1) / 2;
            if (!Menor(i, padre)) break;
            Intercambiar(i, padre);
            i = padre;
        }
    }

    private void Bajar(int i)
    {
        while (i < Count / 2)
        {
            int menor = i * 2 + 1;
            if (menor + 1 < Count && Menor(menor + 1, menor)) menor++;
            if (!Menor(menor, i)) break;
            Intercambiar(i, menor);
            i = menor;
        }
    }
}

/// <summary>Pila LIFO enlazada. Desapilar elimina la referencia de la pila al nodo extraído.</summary>
public sealed class Pila<T>
{
    private sealed record Nodo(T Valor, Nodo? Siguiente);
    private Nodo? cima;
    public int Count { get; private set; }

    public void Apilar(T valor)
    {
        cima = new Nodo(valor, cima);
        Count++;
    }

    public bool IntentarVer(out T valor)
    {
        if (cima is null) { valor = default!; return false; }
        valor = cima.Valor;
        return true;
    }

    public bool IntentarDesapilar(out T valor)
    {
        if (!IntentarVer(out valor)) return false;
        cima = cima!.Siguiente;
        Count--;
        return true;
    }

    public IEnumerable<T> DesdeCima()
    {
        for (var nodo = cima; nodo is not null; nodo = nodo.Siguiente) yield return nodo.Valor;
    }
}

/// <summary>Tabla de dispersión FNV-1a de cadenas con encadenamiento separado y capacidad adaptable.</summary>
public sealed class TablaHash<T>
{
    private sealed class Nodo(string clave, T valor, Nodo? siguiente)
    {
        public readonly string Clave = clave;
        public T Valor = valor;
        public Nodo? Siguiente = siguiente;
    }

    private Nodo?[] cubetas = new Nodo?[16];
    public int Count { get; private set; }
    public int Capacidad => cubetas.Length;
    public double Carga => (double)Count / Capacidad;

    public static uint Dispersar(string clave)
    {
        uint hash = 2166136261u;
        foreach (char caracter in clave) hash = unchecked((hash ^ caracter) * 16777619u);
        return hash;
    }

    private static int Cubeta(uint hash, int capacidad) => (int)(hash % (uint)capacidad);

    public bool Agregar(string clave, T valor)
    {
        ArgumentNullException.ThrowIfNull(clave);
        uint hash = Dispersar(clave);
        int i = Cubeta(hash, Capacidad);
        if (Localizar(clave, i, null) is not null) return false;
        if (Count >= Capacidad - Capacidad / 4)
        {
            Redimensionar(checked(Capacidad * 2));
            i = Cubeta(hash, Capacidad);
        }
        cubetas[i] = new Nodo(clave, valor, cubetas[i]);
        Count++;
        return true;
    }

    public bool Buscar(string clave, out T valor)
    {
        var nodo = Localizar(clave, Cubeta(Dispersar(clave), Capacidad), null);
        valor = nodo is null ? default! : nodo.Valor;
        return nodo is not null;
    }

    public (uint Hash, int Cubeta, string[] Visitadas, bool Encontrada) Trazar(string clave)
    {
        uint hash = Dispersar(clave);
        int i = Cubeta(hash, Capacidad);
        var visitadas = new List<string>();
        var nodo = Localizar(clave, i, visitadas);
        return (hash, i, visitadas.ToArray(), nodo is not null);
    }

    private Nodo? Localizar(string clave, int i, List<string>? visitadas)
    {
        for (var nodo = cubetas[i]; nodo is not null; nodo = nodo.Siguiente)
        {
            visitadas?.Add(nodo.Clave);
            if (string.Equals(clave, nodo.Clave, StringComparison.Ordinal)) return nodo;
        }
        return null;
    }

    public bool Quitar(string clave)
    {
        int i = Cubeta(Dispersar(clave), Capacidad);
        Nodo? anterior = null;
        for (var nodo = cubetas[i]; nodo is not null; nodo = nodo.Siguiente)
        {
            if (string.Equals(clave, nodo.Clave, StringComparison.Ordinal))
            {
                if (anterior is null) cubetas[i] = nodo.Siguiente;
                else anterior.Siguiente = nodo.Siguiente;
                Count--;
                if (Capacidad > 16 && Count <= Capacidad / 4) Redimensionar(Capacidad / 2);
                return true;
            }
            anterior = nodo;
        }
        return false;
    }

    public IEnumerable<T> Valores()
    {
        foreach (var primero in cubetas)
            for (var nodo = primero; nodo is not null; nodo = nodo.Siguiente)
                yield return nodo.Valor;
    }

    private void Redimensionar(int capacidad)
    {
        var nuevas = new Nodo?[capacidad];
        foreach (var primero in cubetas)
        {
            var nodo = primero;
            while (nodo is not null)
            {
                var siguiente = nodo.Siguiente;
                int i = Cubeta(Dispersar(nodo.Clave), capacidad);
                nodo.Siguiente = nuevas[i];
                nuevas[i] = nodo;
                nodo = siguiente;
            }
        }
        cubetas = nuevas;
    }
}
