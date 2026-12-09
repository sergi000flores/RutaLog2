using System.Numerics;

namespace RutaLog.Core;

public enum CriterioOrden { Peso, CodigoPostal, Urgencia }

public static class Ordenacion
{
    public static Comparison<Envio> Comparador(CriterioOrden criterio) => (a, b) =>
    {
        int principal = criterio switch
        {
            CriterioOrden.Peso => a.Datos.Peso.CompareTo(b.Datos.Peso),
            CriterioOrden.CodigoPostal => string.CompareOrdinal(a.Datos.Pedido.CodigoPostal, b.Datos.Pedido.CodigoPostal),
            _ => b.Datos.Pedido.Urgencia.CompareTo(a.Datos.Pedido.Urgencia)
        };
        return principal != 0 ? principal : a.Turno.CompareTo(b.Turno);
    };

    /// <summary>QuickSort de tres vías con pivote mediana de tres y respaldo HeapSort.</summary>
    public static void QuickSort<T>(T[] datos, Comparison<T> comparar)
    {
        if (datos.Length < 2) return;
        Particionar(datos, 0, datos.Length - 1, 2 * BitOperations.Log2((uint)datos.Length), comparar);
    }

    private static void Particionar<T>(T[] datos, int inicio, int fin, int profundidad, Comparison<T> cmp)
    {
        while (inicio < fin)
        {
            if (profundidad == 0)
            {
                HeapSort(datos, inicio, fin, cmp);
                return;
            }
            profundidad--;
            T pivote = Mediana(datos[inicio], datos[inicio + (fin - inicio) / 2], datos[fin], cmp);
            int menor = inicio;
            int mayor = fin;
            int i = inicio;
            while (i <= mayor)
            {
                int resultado = cmp(datos[i], pivote);
                if (resultado < 0) Intercambiar(datos, menor++, i++);
                else if (resultado > 0) Intercambiar(datos, i, mayor--);
                else i++;
            }
            // Solo recurre sobre el intervalo menor. El mayor se procesa en el bucle.
            if (menor - inicio < fin - mayor)
            {
                Particionar(datos, inicio, menor - 1, profundidad, cmp);
                inicio = mayor + 1;
            }
            else
            {
                Particionar(datos, mayor + 1, fin, profundidad, cmp);
                fin = menor - 1;
            }
        }
    }

    private static T Mediana<T>(T a, T b, T c, Comparison<T> cmp)
    {
        if (cmp(a, b) > 0) (a, b) = (b, a);
        if (cmp(b, c) > 0) (b, c) = (c, b);
        return cmp(a, b) > 0 ? a : b;
    }

    private static void HeapSort<T>(T[] datos, int inicio, int fin, Comparison<T> cmp)
    {
        int longitud = fin - inicio + 1;
        for (int i = longitud / 2 - 1; i >= 0; i--) Hundir(datos, inicio, i, longitud, cmp);
        for (int ultimo = longitud - 1; ultimo > 0; ultimo--)
        {
            Intercambiar(datos, inicio, inicio + ultimo);
            Hundir(datos, inicio, 0, ultimo, cmp);
        }
    }

    private static void Hundir<T>(T[] datos, int inicio, int i, int longitud, Comparison<T> cmp)
    {
        while (i < longitud / 2)
        {
            int mayor = i * 2 + 1;
            if (mayor + 1 < longitud && cmp(datos[inicio + mayor + 1], datos[inicio + mayor]) > 0) mayor++;
            if (cmp(datos[inicio + i], datos[inicio + mayor]) >= 0) break;
            Intercambiar(datos, inicio + i, inicio + mayor);
            i = mayor;
        }
    }

    private static void Intercambiar<T>(T[] datos, int a, int b) => (datos[a], datos[b]) = (datos[b], datos[a]);

    /// <summary>MergeSort iterativo estable. Reutiliza un único búfer auxiliar de longitud n.</summary>
    public static void MergeSort<T>(T[] datos, Comparison<T> comparar)
    {
        if (datos.Length < 2) return;
        var origen = datos;
        var destino = new T[datos.Length];
        for (long ancho = 1; ancho < datos.Length; ancho *= 2)
        {
            for (long inicio = 0; inicio < datos.Length; inicio += 2 * ancho)
            {
                int mitad = (int)Math.Min(inicio + ancho, datos.Length);
                int fin = (int)Math.Min(inicio + 2 * ancho, datos.Length);
                Mezclar(origen, destino, (int)inicio, mitad, fin, comparar);
            }
            (origen, destino) = (destino, origen);
        }
        if (!ReferenceEquals(origen, datos)) Array.Copy(origen, datos, datos.Length);
    }

    private static void Mezclar<T>(T[] origen, T[] destino, int inicio, int mitad, int fin, Comparison<T> cmp)
    {
        int izquierda = inicio;
        int derecha = mitad;
        for (int i = inicio; i < fin; i++)
        {
            if (izquierda < mitad && (derecha == fin || cmp(origen[izquierda], origen[derecha]) <= 0))
                destino[i] = origen[izquierda++];
            else
                destino[i] = origen[derecha++];
        }
    }
}
