# RutaLog · Operaciones logísticas

Proyecto Integrador III del Tecnológico Nacional de México. Entrega individual para **Estructura de Datos (AED-1026)**. Aplicación de escritorio en C# y Windows Forms sobre .NET 8.

## Abrir en Visual Studio

1. Extrae la carpeta completa. Abre `RutaLog.sln` en **Visual Studio 2022 17.8 o posterior**, en Windows, con la carga de trabajo **Desarrollo de escritorio de .NET** y el SDK .NET 8.
2. En el **Explorador de soluciones**, haz clic derecho en `RutaLog.WinForms` y elige **Establecer como proyecto de inicio**. Confirma que la barra superior muestra `RutaLog.WinForms` y pulsa **F5** o **Ctrl+F5**. Si aparece el aviso de biblioteca de clases, revisa el proyecto de inicio. Para compilar la solución sin ejecutarla, pulsa **Ctrl+Mayús+B**.
3. La primera apertura carga 27 envíos ficticios, con orígenes y destinos variados, y reparte las tres unidades en Hub Norte, Almacén central y Hub Sur. Si ya abriste una versión anterior, borra `%LOCALAPPDATA%\RutaLog\almacen.json` para ver estos datos. El catálogo, la flota, la auditoría y la pila se guardan en `%LOCALAPPDATA%\RutaLog\almacen.json`. Los cambios del grafo se guardan en `%LOCALAPPDATA%\RutaLog\red.json`.


## Demostración

| Pantalla | Operación verificable |
|---|---|
| Catálogo | Busca `RL-1002`. Revisa el valor FNV-1a, la cubeta y las comparaciones. Busca `ZZ-9999` para ver una búsqueda fallida en una cubeta ocupada. |
| Despacho | **Almacén central → Punto Río** (11 km, por Hub Norte y Hub Centro): 6 de las 15 guías del origen, `RL-1002`, `RL-1003`, `RL-1005`, `RL-1007`, `RL-1008` y `RL-1009`. **Almacén central → Punto Parque** (por Hub Oriente y Zona industrial): otras 6 guías, 560.5 kg, más de lo que carga el Furgón de 350 kg; «Sugerir carga» elige por urgencia y turno. **Hub Sur → Punto Sierra** con el Camión de carga: 5 guías y 1,340 kg; la sugerencia llena 1,040 kg y deja fuera `RL-1022`. **Hub Norte → Punto Sierra** con la Van urbana de 120 kg: 3 guías y 153 kg; la sugerencia deja fuera `RL-1025`. Selecciona una unidad, pulsa «Sugerir carga» y después «Iniciar viaje». |
| Flota | Selecciona la unidad en viaje. Confirma cada llegada y marca las entregas correspondientes a la parada. Tras la última entrega, la unidad queda disponible en Punto Río. |
| Bitácora | Revierte una entrega, una llegada o una salida. Revisa que se restauren la carga, la ubicación y el estado. |
| Red logística | Calcula Almacén central → Punto Río. Distancia inicial de 11 km. Cierra el tramo Almacén central–Hub Norte y observa 13 km. |
| Conexiones | Selecciona Punto Sierra en el mapa y marca «Solo del vértice seleccionado» para ver sus tramos. Pulsa «Aislar vértice» y calcula una ruta hacia ese destino para obtener «Sin ruta». Luego pulsa «Quitar aislamiento». |
| Rendimiento | Ejecuta el banco. Alterna CPU y comparaciones, y cambia entre ordenamiento y búsqueda. Exporta el CSV. |

**Atajos** · Ctrl+N abre el registro, Ctrl+F abre la búsqueda, Ctrl+Z revierte el último cambio.

En **Conexiones**, usa **Nuevo vértice** para dar de alta un punto y **Conectar vértices** para elegir sus dos extremos y la distancia. Los tramos son de doble sentido. Al quitar el aislamiento, vuelven a estar disponibles los tramos abiertos cuyo otro extremo también esté habilitado. Usa **Editar tramo** para cambiar su distancia o reabrir un tramo cerrado.

En **Despacho**, el **Punto de partida** limita la lista a las guías pendientes de esa ubicación. El **Destino final** calcula el camino transitable más corto y conserva solo las guías cuyo destino está en él. En caso de empate se elige el camino de menos tramos. Puedes marcar la carga a mano o usar **Sugerir carga** para incluir guías por urgencia y turno hasta donde permita la capacidad. **Iniciar viaje** carga la selección en una sola unidad disponible en el origen.

En **Flota**, **Última ubicación** muestra el último punto registrado. **Confirmar llegada** avanza a la siguiente parada con guías a bordo para entregar. **Marcar entrega** registra la entrega de la guía seleccionada. La ruta elegida filtra qué paquetes pueden viajar. La unidad termina en el destino de la última guía cargada, aunque la ruta de referencia siga más lejos. Usa **Reasignar ubicación** para registrar el nuevo punto de una unidad disponible. La ubicación se registra dentro de la aplicación. Para archivos de versiones anteriores, las unidades libres se inicializan en Almacén central y las que tienen carga toman el origen de la primera guía pendiente de entregar.

## Código y evidencias

| Ruta | Contenido |
|---|---|
| `RutaLog.Core/Estructuras.cs` | Heap binario con referencias, pila enlazada, hash con encadenamiento y rehash. |
| `RutaLog.Core/Almacen.cs` | Modelos, reglas de negocio, reversión y persistencia JSON. |
| `RutaLog.Core/RedLogistica.cs` | Grafo ponderado, Dijkstra con decrease-key y reconstrucción recursiva. |
| `RutaLog.Core/Ordenacion.cs` | QuickSort introspectivo y MergeSort estable. |
| `RutaLog.Core/BancoPruebas.cs` | Banco empírico reproducible con CPU, tiempo real, comparaciones y CSV. |
| `RutaLog.WinForms/` | Presentación, gráficas, mapa y diálogos. |
| `RutaLog.Pruebas/` | Pruebas ejecutables de regresión y estrés. |
| `ejemplos/` | Salida real de pruebas, trazas y resultados del banco. |
| `documentacion/` | Reporte, presentación y guion de exposición individual. |

## Compilar y reproducir

Ejecuta en la carpeta de la solución con .NET 8.

```powershell
dotnet build RutaLog.sln -c Release
dotnet run --project RutaLog.Pruebas -c Release
dotnet run --project RutaLog.Pruebas -c Release -- --trazas
dotnet run --project RutaLog.Pruebas -c Release -- --benchmark ejemplos/rendimiento.csv
```

El núcleo y el ejecutable de pruebas funcionan también en Linux. La interfaz Windows Forms requiere Windows para su ejecución nativa. La compilación de la solución y las pruebas incluidas se verificaron con .NET 8. Completa los campos institucionales del reporte y la portada de las diapositivas con tus datos antes de la entrega.
