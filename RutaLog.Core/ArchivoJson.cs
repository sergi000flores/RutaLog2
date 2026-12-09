using System.Text.Json;

namespace RutaLog.Core;

/// <summary>Escribe en el mismo directorio y publica mediante reemplazo para evitar archivos parciales.</summary>
internal sealed class ArchivoJson<T>(string ruta, string mensajeVacio) where T : class
{
    private static readonly JsonSerializerOptions Opciones = new() { WriteIndented = true };

    public T? Leer()
    {
        if (!File.Exists(ruta)) return null;
        using var stream = File.OpenRead(ruta);
        return JsonSerializer.Deserialize<T>(stream, Opciones) ?? throw new InvalidDataException(mensajeVacio);
    }

    public void Guardar(T estado)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(ruta))!);
        string temporal = ruta + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporal, FileMode.CreateNew, FileAccess.Write))
            {
                JsonSerializer.Serialize(stream, estado, Opciones);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporal, ruta, overwrite: true);
        }
        finally
        {
            try { File.Delete(temporal); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
