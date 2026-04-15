using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace StockTiendaElectronica
{
    // ===== Dominio =====
    enum Categoria
    {
        Audio = 1,
        Video = 2,
        Computacion = 3,
        Accesorios = 4,
        Hogar = 5
    }

    enum TipoMovimiento
    {
        Alta = 1,
        Reposicion = 2,
        Venta = 3,
        Modificacion = 4
    }

    class Producto
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public Categoria Categoria { get; set; }
        public decimal Precio { get; set; }
        public int Stock { get; set; }
        public int StockMinimo { get; set; }

        public override string ToString()
            => $"[{Id}] {Nombre} | {Categoria} | Precio: ${Precio:F2} | Stock: {Stock} (Min: {StockMinimo})";
    }

    class Movimiento
    {
        public DateTime Fecha { get; set; } = DateTime.Now;
        public TipoMovimiento Tipo { get; set; }
        public int ProductoId { get; set; }
        public string ProductoNombre { get; set; } = string.Empty;
        public int? Cantidad { get; set; } // reposición/venta
        public int StockAntes { get; set; }
        public int StockDespues { get; set; }
        public decimal PrecioUnitario { get; set; }
        public decimal? Total { get; set; } // ventas
        public string? Notas { get; set; }
    }

    // ===== Persistencia JSON (inventario) =====
    class InventarioFileStore
    {
        private readonly string _path;
        private readonly JsonSerializerOptions _json = new()
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        private class Snapshot
        {
            public int NextId { get; set; }
            public List<Producto> Items { get; set; } = new();
        }

        public InventarioFileStore(string path) => _path = path;

        public (int nextId, List<Producto> items) LoadOrSeed(Func<(int nextId, List<Producto> items)> seed)
        {
            try
            {
                if (File.Exists(_path))
                {
                    var text = File.ReadAllText(_path);
                    var snap = JsonSerializer.Deserialize<Snapshot>(text, _json);
                    if (snap != null)
                        return (snap.NextId, snap.Items);
                }
            }
            catch { }

            var seeded = seed();
            Save(seeded.nextId, seeded.items);
            return seeded;
        }

        public void Save(int nextId, IEnumerable<Producto> items)
        {
            try
            {
                if (File.Exists(_path))
                {
                    var backup = _path + "." + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".bak";
                    File.Copy(_path, backup, true);
                }
                var snap = new Snapshot { NextId = nextId, Items = items.ToList() };
                var text = JsonSerializer.Serialize(snap, _json);
                File.WriteAllText(_path, text);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️ No se pudo guardar inventario: {ex.Message}");
            }
        }
    }

    // ===== Persistencia JSON (historial de movimientos) =====
    class MovimientoStore
    {
        private readonly string _path;
        private readonly JsonSerializerOptions _json = new()
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        public MovimientoStore(string path) => _path = path;

        public List<Movimiento> LoadAll()
        {
            try
            {
                if (!File.Exists(_path)) return new List<Movimiento>();
                var text = File.ReadAllText(_path);
                return JsonSerializer.Deserialize<List<Movimiento>>(text, _json) ?? new List<Movimiento>();
            }
            catch
            {
                return new List<Movimiento>();
            }
        }

        public void Append(Movimiento mov)
        {
            try
            {
                var list = LoadAll();
                list.Add(mov);
                var text = JsonSerializer.Serialize(list, _json);
                File.WriteAllText(_path, text);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️ No se pudo guardar el movimiento: {ex.Message}");
            }
        }
    }

    // ===== Lógica de negocio =====
    class InventarioService
    {
        private readonly List<Producto> _items;
        private int _nextId;
        private readonly InventarioFileStore? _store;
        private readonly MovimientoStore? _movStore;

        public InventarioService(InventarioFileStore? store = null, MovimientoStore? movStore = null)
        {
            _store = store;
            _movStore = movStore;

            if (_store is null)
            {
                _items = Seed(out _nextId);
            }
            else
            {
                var loaded = _store.LoadOrSeed(() =>
                {
                    var list = Seed(out var tmp);
                    return (tmp, list);
                });
                _nextId = loaded.nextId;
                _items = loaded.items;
                if (_items.Any()) _nextId = Math.Max(_nextId, _items.Max(p => p.Id) + 1);
            }
        }

        private static List<Producto> Seed(out int nextId)
        {
            var list = new List<Producto>
            {
                new Producto { Id = 1, Nombre = "Auriculares Sony WH-CH520", Categoria = Categoria.Audio, Precio = 89999m, Stock = 12, StockMinimo = 5 },
                new Producto { Id = 2, Nombre = "Smart TV 43\" LG 4K", Categoria = Categoria.Video, Precio = 499999m, Stock = 4, StockMinimo = 2 },
                new Producto { Id = 3, Nombre = "Mouse Logitech G203", Categoria = Categoria.Accesorios, Precio = 24999m, Stock = 18, StockMinimo = 6 },
                new Producto { Id = 4, Nombre = "Notebook Lenovo i5 16GB/512", Categoria = Categoria.Computacion, Precio = 1299999m, Stock = 3, StockMinimo = 2 }
            };
            nextId = list.Max(p => p.Id) + 1;
            return list;
        }

        private void Persist() => _store?.Save(_nextId, _items);
        private void Log(Movimiento m) => _movStore?.Append(m);

        public IEnumerable<Producto> Listar(string? filtroNombre = null, Categoria? filtroCategoria = null)
        {
            var q = _items.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(filtroNombre))
                q = q.Where(p => p.Nombre.Contains(filtroNombre, StringComparison.OrdinalIgnoreCase));
            if (filtroCategoria.HasValue)
                q = q.Where(p => p.Categoria == filtroCategoria.Value);
            return q.OrderBy(p => p.Id);
        }

        public Producto? BuscarPorId(int id) => _items.FirstOrDefault(p => p.Id == id);

        public Producto Agregar(Producto p)
        {
            p.Nombre = (p.Nombre ?? string.Empty).Trim();
            if (p.Nombre.Length == 0) throw new ArgumentException("El nombre no puede estar vacío.");
            if (p.Nombre.Length > 80) throw new ArgumentException("El nombre no puede superar 80 caracteres.");
            if (_items.Any(x => x.Nombre.Equals(p.Nombre, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Ya existe un producto con ese nombre.");
            if (p.Precio <= 0) throw new ArgumentException("El precio debe ser mayor a 0.");
            if (p.Stock < 0) throw new ArgumentException("El stock no puede ser negativo.");
            if (p.StockMinimo < 0) throw new ArgumentException("El stock mínimo no puede ser negativo.");

            p.Id = _nextId++;
            p.Precio = decimal.Round(p.Precio, 2, MidpointRounding.AwayFromZero);
            _items.Add(p);
            Persist();

            Log(new Movimiento
            {
                Tipo = TipoMovimiento.Alta,
                ProductoId = p.Id,
                ProductoNombre = p.Nombre,
                Cantidad = p.Stock,
                StockAntes = 0,
                StockDespues = p.Stock,
                PrecioUnitario = p.Precio,
                Total = null,
                Notas = "Alta de producto"
            });

            return p;
        }

        public void Reponer(int id, int cantidad)
        {
            var prod = BuscarPorId(id) ?? throw new KeyNotFoundException("Producto no encontrado.");
            if (cantidad <= 0) throw new ArgumentException("La cantidad a reponer debe ser mayor a 0.");
            var antes = prod.Stock;
            checked { prod.Stock += cantidad; }
            Persist();

            Log(new Movimiento
            {
                Tipo = TipoMovimiento.Reposicion,
                ProductoId = prod.Id,
                ProductoNombre = prod.Nombre,
                Cantidad = cantidad,
                StockAntes = antes,
                StockDespues = prod.Stock,
                PrecioUnitario = prod.Precio,
                Total = null,
                Notas = "Reposición"
            });
        }

        public (Producto producto, int cantidad, decimal total) Vender(int id, int cantidad)
        {
            var prod = BuscarPorId(id) ?? throw new KeyNotFoundException("Producto no encontrado.");
            if (cantidad <= 0) throw new ArgumentException("La cantidad a vender debe ser mayor a 0.");
            if (cantidad > prod.Stock) throw new InvalidOperationException("No hay stock suficiente para la venta.");
            var antes = prod.Stock;
            prod.Stock -= cantidad;
            Persist();

            var total = prod.Precio * cantidad;

            Log(new Movimiento
            {
                Tipo = TipoMovimiento.Venta,
                ProductoId = prod.Id,
                ProductoNombre = prod.Nombre,
                Cantidad = cantidad,
                StockAntes = antes,
                StockDespues = prod.Stock,
                PrecioUnitario = prod.Precio,
                Total = total,
                Notas = "Venta"
            });

            return (prod, cantidad, total);
        }

        public void Modificar(Producto actualizado)
        {
            var actual = BuscarPorId(actualizado.Id) ?? throw new KeyNotFoundException("Producto no encontrado.");
            var nuevoNombre = (actualizado.Nombre ?? string.Empty).Trim();
            if (nuevoNombre.Length == 0) throw new ArgumentException("El nombre no puede estar vacío.");
            if (nuevoNombre.Length > 80) throw new ArgumentException("El nombre no puede superar 80 caracteres.");
            if (_items.Any(x => x.Id != actualizado.Id && x.Nombre.Equals(nuevoNombre, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Ya existe otro producto con ese nombre.");
            if (actualizado.Precio <= 0) throw new ArgumentException("El precio debe ser mayor a 0.");
            if (actualizado.Stock < 0) throw new ArgumentException("El stock no puede ser negativo.");
            if (actualizado.StockMinimo < 0) throw new ArgumentException("El stock mínimo no puede ser negativo.");

            var antes = actual.Stock;

            actual.Nombre = nuevoNombre;
            actual.Categoria = actualizado.Categoria;
            actual.Precio = decimal.Round(actualizado.Precio, 2, MidpointRounding.AwayFromZero);
            actual.Stock = actualizado.Stock;
            actual.StockMinimo = actualizado.StockMinimo;
            Persist();

            Log(new Movimiento
            {
                Tipo = TipoMovimiento.Modificacion,
                ProductoId = actual.Id,
                ProductoNombre = actual.Nombre,
                Cantidad = null,
                StockAntes = antes,
                StockDespues = actual.Stock,
                PrecioUnitario = actual.Precio,
                Total = null,
                Notas = "Modificación de datos"
            });
        }

        public IEnumerable<Producto> SugeridosParaReponer()
            => _items.Where(p => p.Stock <= p.StockMinimo).OrderBy(p => p.Stock - p.StockMinimo);
    }

    // ===== Entrada de datos =====
    static class Input
    {
        private static readonly CultureInfo[] Culturas = new[]
        {
            CultureInfo.GetCultureInfo("es-AR"),
            CultureInfo.InvariantCulture
        };

        public static string? ReadText(string prompt, bool required = true, bool allowCancel = true)
        {
            while (true)
            {
                Console.Write(prompt);
                var s = Console.ReadLine();
                if (allowCancel && s?.Trim().Equals("x", StringComparison.OrdinalIgnoreCase) == true) return null;
                if (!required || !string.IsNullOrWhiteSpace(s)) return s!.Trim();
                Console.WriteLine("⚠️  El texto no puede estar vacío. (o escribe 'x' para cancelar)");
            }
        }

        public static int? ReadInt(string prompt, int? min = null, int? max = null, bool allowCancel = true)
        {
            while (true)
            {
                Console.Write(prompt);
                var s = Console.ReadLine();
                if (allowCancel && s?.Trim().Equals("x", StringComparison.OrdinalIgnoreCase) == true) return null;
                if (int.TryParse(s, out int n) && (!min.HasValue || n >= min) && (!max.HasValue || n <= max))
                    return n;
                Console.WriteLine($"⚠️  Ingresa un número válido{Rango(min, max)}. (o 'x' para cancelar)");
            }
        }

        public static decimal? ReadDecimal(string prompt, decimal? min = null, decimal? max = null, bool allowCancel = true)
        {
            while (true)
            {
                Console.Write(prompt);
                var s = Console.ReadLine();
                if (allowCancel && s?.Trim().Equals("x", StringComparison.OrdinalIgnoreCase) == true) return null;
                foreach (var c in Culturas)
                {
                    if (decimal.TryParse(s, NumberStyles.Number, c, out decimal d) &&
                        (!min.HasValue || d >= min) && (!max.HasValue || d <= max))
                        return d;
                }
                Console.WriteLine($"⚠️  Ingresa un decimal válido{Rango(min, max)}. (o 'x' para cancelar)");
            }
        }

        public static TEnum? ReadEnum<TEnum>(string prompt, bool allowCancel = true) where TEnum : struct, Enum
        {
            var values = Enum.GetValues(typeof(TEnum)).Cast<TEnum>().ToList();
            while (true)
            {
                Console.WriteLine(prompt);
                foreach (var v in values)
                    Console.WriteLine($"  {(int)(object)v}. {v}");
                Console.Write("Opción: ");
                var s = Console.ReadLine();
                if (allowCancel && s?.Trim().Equals("x", StringComparison.OrdinalIgnoreCase) == true) return null;
                if (int.TryParse(s, out int n) && values.Any(v => (int)(object)v == n))
                    return values.First(v => (int)(object)v == n);
                Console.WriteLine("⚠️  Selección inválida. (o 'x' para cancelar)");
            }
        }

        // Fecha opcional con ENTER=omitir, 'x'=cancelar
        public static (bool cancel, DateTime? value) ReadDateOptional(string prompt)
        {
            string[] formatos = { "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d-M-yyyy" };
            while (true)
            {
                Console.Write(prompt);
                var s = Console.ReadLine();
                if (s?.Trim().Equals("x", StringComparison.OrdinalIgnoreCase) == true) return (true, null);
                if (string.IsNullOrWhiteSpace(s)) return (false, null);
                if (DateTime.TryParseExact(s!, formatos, CultureInfo.GetCultureInfo("es-AR"), DateTimeStyles.None, out var d) ||
                    DateTime.TryParse(s!, out d))
                    return (false, d.Date);
                Console.WriteLine("⚠️  Fecha inválida. Formato sugerido: dd/MM/yyyy (ENTER omite, 'x' cancela)");
            }
        }

        private static string Rango<T>(T? min, T? max) where T : struct
        {
            if (min.HasValue && max.HasValue) return $" entre {min} y {max}";
            if (min.HasValue) return $" (mínimo {min})";
            if (max.HasValue) return $" (máximo {max})";
            return string.Empty;
        }
    }

    // ===== UI de consola =====
    class Program
    {
        static void LimpiarPantalla()
        {
            Console.Clear();
            Console.WriteLine("==== Sistema de Gestión de Stock - NeoStock ====");
            Console.WriteLine();
        }

        static void Pausa()
        {
            Console.WriteLine();
            Console.Write("Presioná ENTER para volver al menú...");
            Console.ReadLine();
        }

        static void Main()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.Title = "Sistema de Gestión de Stock - Tienda de Electrónica";

            var cultura = CultureInfo.GetCultureInfo("es-AR");
            CultureInfo.DefaultThreadCurrentCulture = cultura;
            CultureInfo.DefaultThreadCurrentUICulture = cultura;

            var baseDir = AppContext.BaseDirectory;
            var dataPath = Path.Combine(baseDir, "inventario.json");
            var movPath = Path.Combine(baseDir, "movimientos.json");
            var csvInvPath = Path.Combine(baseDir, "inventario.csv");
            var csvMovPath = Path.Combine(baseDir, "movimientos.csv");

            var store = new InventarioFileStore(dataPath);
            var movStore = new MovimientoStore(movPath);
            var inventario = new InventarioService(store, movStore);

            LimpiarPantalla();
            Bienvenida(dataPath, movPath, csvInvPath, csvMovPath);

            while (true)
            {
                Console.WriteLine("========= MENÚ PRINCIPAL =========");
                Console.WriteLine("1) Consultar lista de productos");
                Console.WriteLine("2) Dar de alta producto");
                Console.WriteLine("3) Reposición de stock (sugeridos y manual)");
                Console.WriteLine("4) Venta");
                Console.WriteLine("5) Modificar datos de un producto");
                Console.WriteLine("6) Exportar inventario a CSV");
                Console.WriteLine("7) Ver historial de movimientos");
                Console.WriteLine("8) Exportar historial a CSV");
                Console.WriteLine("9) Filtrar historial (por fecha/tipo) y exportar");
                Console.WriteLine("0) Salir");
                Console.WriteLine("==================================");

                var op = Input.ReadInt("Elegí una opción: ", 0, 9, allowCancel: false) ?? 0;
                Console.WriteLine();

                try
                {
                    switch (op)
                    {
                        case 1:
                            LimpiarPantalla(); Consultar(inventario); Pausa(); LimpiarPantalla(); break;
                        case 2:
                            LimpiarPantalla(); Alta(inventario); Pausa(); LimpiarPantalla(); break;
                        case 3:
                            LimpiarPantalla(); Reposicion(inventario); Pausa(); LimpiarPantalla(); break;
                        case 4:
                            LimpiarPantalla(); Venta(inventario); Pausa(); LimpiarPantalla(); break;
                        case 5:
                            LimpiarPantalla(); Modificar(inventario); Pausa(); LimpiarPantalla(); break;
                        case 6:
                            LimpiarPantalla(); ExportarCsvInventario(inventario, csvInvPath); Pausa(); LimpiarPantalla(); break;
                        case 7:
                            LimpiarPantalla(); VerHistorial(movStore); Pausa(); LimpiarPantalla(); break;
                        case 8:
                            LimpiarPantalla(); ExportarHistorialCsv(movStore, csvMovPath, null, null, null); Pausa(); LimpiarPantalla(); break;
                        case 9:
                            LimpiarPantalla(); FiltrarYExportarHistorial(movStore, csvMovPath); Pausa(); LimpiarPantalla(); break;
                        case 0:
                            if (Confirmar("¿Deseás salir del sistema?")) { Despedida(); return; }
                            Console.WriteLine("Operación cancelada. Volviendo al menú…");
                            break;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"❌ Error: {ex.Message}");
                    Pausa();
                    LimpiarPantalla();
                }
            }
        }

        static bool Confirmar(string pregunta)
        {
            Console.Write(pregunta + " (s/n): ");
            var r = Console.ReadLine();
            return r != null && r.Trim().ToLower().StartsWith("s");
        }

        static void Bienvenida(string dataPath, string movPath, string csvInvPath, string csvMovPath)
        {
            Console.WriteLine("╔══════════════════════════════════════════════╗");
            Console.WriteLine("║  Bienvenido/a al Sistema de Gestión de Stock ║");
            Console.WriteLine("║        Tienda de Electrónica \"NeoStock\"      ║");
            Console.WriteLine("╚══════════════════════════════════════════════╝");
            Console.WriteLine("Tip: en cualquier ingreso escribe 'x' para cancelar y volver al menú.\n");
            Console.WriteLine($"Inventario JSON : {dataPath}");
            Console.WriteLine($"Movimientos JSON: {movPath}");
            Console.WriteLine($"Inventario CSV  : {csvInvPath}");
            Console.WriteLine($"Movimientos CSV : {csvMovPath}\n");
        }

        static void Despedida()
        {
            Console.WriteLine("\nGracias por usar NeoStock. ¡Que los bits te acompañen! ⚡");
        }

        // 1) Consultar
        static void Consultar(InventarioService inv)
        {
            var filtron = Input.ReadText("Filtro por nombre (ENTER para todos, 'x' cancela): ", required: false);
            if (filtron is null) return;

            Console.WriteLine();
            var cate = Input.ReadEnum<Categoria>("Filtrar por categoría (opcional):\n(Escribe 'x' para omitir)");
            if (cate is null) Console.WriteLine("Sin filtro de categoría.");
            Console.WriteLine();

            var lista = inv.Listar(string.IsNullOrWhiteSpace(filtron) ? null : filtron, cate).ToList();

            if (!lista.Any())
            {
                Console.WriteLine("No hay productos que coincidan con el filtro.");
                return;
            }

            Console.WriteLine("ID | NOMBRE                               | CATEGORÍA     | PRECIO       | STOCK (MIN)");
            Console.WriteLine("---+---------------------------------------+---------------+--------------+------------");
            foreach (var p in lista)
            {
                Console.WriteLine($"{p.Id,2} | {Trunc(p.Nombre,37),-37} | {p.Categoria,-13} | ${p.Precio,10:F2} | {p.Stock,3} ({p.StockMinimo})");
            }
            Console.WriteLine($"\nTotal: {lista.Count} producto(s)");
        }

        // 2) Alta
        static void Alta(InventarioService inv)
        {
            var nombre = Input.ReadText("Nombre del producto: ");
            if (nombre is null) return;

            var cat = Input.ReadEnum<Categoria>("Seleccioná la categoría:");
            if (cat is null) return;

            var precio = Input.ReadDecimal("Precio (usar . o ,): ", min: 0.01m);
            if (precio is null) return;

            var stock = Input.ReadInt("Stock inicial: ", min: 0);
            if (stock is null) return;

            var min = Input.ReadInt("Stock mínimo (umbral de reposición): ", min: 0);
            if (min is null) return;

            var p = new Producto
            {
                Nombre = nombre!,
                Categoria = cat.Value,
                Precio = precio.Value,
                Stock = stock.Value,
                StockMinimo = min.Value
            };

            inv.Agregar(p);
            Console.WriteLine($"✅ Alta ok. {p}");
        }

        // 3) Reposición
        static void Reposicion(InventarioService inv)
        {
            Console.WriteLine("Sugeridos para reponer (Stock <= Mínimo):");
            var sug = inv.SugeridosParaReponer().ToList();
            if (!sug.Any())
            {
                Console.WriteLine("✔ No hay productos bajo el umbral. Podés reponer manualmente igual.\n");
            }
            else
            {
                foreach (var p in sug) Console.WriteLine($"  {p}");
                Console.WriteLine();
            }

            var id = Input.ReadInt("ID de producto a reponer ('x' cancela): ", min: 1);
            if (id is null) return;
            var cant = Input.ReadInt("Cantidad a ingresar: ", min: 1);
            if (cant is null) return;

            inv.Reponer(id.Value, cant.Value);
            var p2 = inv.BuscarPorId(id.Value)!;
            Console.WriteLine($"✅ Reposición ok. Nuevo stock de \"{p2.Nombre}\": {p2.Stock}");
        }

        // 4) Venta
        static void Venta(InventarioService inv)
        {
            var id = Input.ReadInt("ID de producto a vender ('x' cancela): ", min: 1);
            if (id is null) return;
            var cant = Input.ReadInt("Cantidad: ", min: 1);
            if (cant is null) return;

            var (prod, cantidad, total) = inv.Vender(id.Value, cant.Value);

            Console.WriteLine("\n========== TICKET ==========");
            Console.WriteLine($"Fecha    : {DateTime.Now:dd/MM/yyyy HH:mm}");
            Console.WriteLine($"Producto : {prod.Nombre}");
            Console.WriteLine($"Precio   : ${prod.Precio:F2}");
            Console.WriteLine($"Cantidad : {cantidad}");
            Console.WriteLine($"TOTAL    : ${total:F2}");
            Console.WriteLine("----------------------------");
            Console.WriteLine($"Stock restante de \"{prod.Nombre}\": {prod.Stock}");
            Console.WriteLine("============================");

            if (prod.Stock <= prod.StockMinimo)
                Console.WriteLine("⚠️ Atención: el producto alcanzó o está por debajo del stock mínimo. Considerá reponer.");
        }

        // 5) Modificar
        static void Modificar(InventarioService inv)
        {
            var id = Input.ReadInt("ID del producto a modificar ('x' cancela): ", min: 1);
            if (id is null) return;

            var actual = inv.BuscarPorId(id.Value);
            if (actual is null)
            {
                Console.WriteLine("No existe un producto con ese ID.");
                return;
            }

            Console.WriteLine($"Actual: {actual}");
            Console.WriteLine("Dejá vacío un campo para conservar el valor actual (o 'x' para cancelar).");

            var nombre = Input.ReadText($"Nombre [{actual.Nombre}]: ", required: false);
            if (nombre is null) return;
            if (string.IsNullOrWhiteSpace(nombre)) nombre = actual.Nombre;

            var cat = ElegirCategoriaOpcional(actual.Categoria);
            if (cat is null) return;

            var precioOpt = Input.ReadDecimal("Precio (ENTER conserva): ", min: 0.01m);
            if (precioOpt == null) precioOpt = actual.Precio;

            var stockOpt = Input.ReadInt("Stock (ENTER conserva): ", min: 0);
            if (stockOpt == null) stockOpt = actual.Stock;

            var minOpt = Input.ReadInt("Stock mínimo (ENTER conserva): ", min: 0);
            if (minOpt == null) minOpt = actual.StockMinimo;

            var actualizado = new Producto
            {
                Id = actual.Id,
                Nombre = nombre!,
                Categoria = cat.Value,
                Precio = precioOpt.Value,
                Stock = stockOpt.Value,
                StockMinimo = minOpt.Value
            };

            inv.Modificar(actualizado);
            Console.WriteLine("✅ Modificación ok.");
            Console.WriteLine(inv.BuscarPorId(actual.Id));
        }

        // 6) Exportar inventario CSV
        static void ExportarCsvInventario(InventarioService inv, string csvPath)
        {
            var items = inv.Listar().ToList();
            using var sw = new StreamWriter(csvPath, false, System.Text.Encoding.UTF8);
            sw.WriteLine("Id;Nombre;Categoria;Precio;Stock;StockMinimo");
            foreach (var p in items)
                sw.WriteLine($"{p.Id};\"{p.Nombre.Replace("\"", "\"\"")}\";{p.Categoria};{p.Precio:F2};{p.Stock};{p.StockMinimo}");
            Console.WriteLine($"📄 Inventario CSV generado en: {csvPath}");
        }

        // 7) Ver historial (últimos 50)
        static void VerHistorial(MovimientoStore movStore)
        {
            var lista = movStore.LoadAll()
                                .OrderByDescending(m => m.Fecha)
                                .Take(50)
                                .ToList();

            if (!lista.Any()) { Console.WriteLine("No hay movimientos registrados."); return; }

            Console.WriteLine("==== Últimos movimientos ====\n");
            foreach (var m in lista)
            {
                var cantTxt = m.Cantidad.HasValue ? $" | Cant: {m.Cantidad}" : "";
                var totalTxt = m.Total.HasValue ? $" | Total: ${m.Total.Value:F2}" : "";
                Console.WriteLine($"{m.Fecha:dd/MM/yyyy HH:mm} | {m.Tipo,-12} | [{m.ProductoId}] {m.ProductoNombre} | " +
                                  $"Stock: {m.StockAntes}→{m.StockDespues} | Precio: ${m.PrecioUnitario:F2}{cantTxt}{totalTxt}");
                if (!string.IsNullOrWhiteSpace(m.Notas))
                    Console.WriteLine($"  - {m.Notas}");
            }
        }

        // 8) Exportar historial CSV (todo o filtrado)
        static void ExportarHistorialCsv(MovimientoStore movStore, string csvPath,
                                         DateTime? desde, DateTime? hasta, TipoMovimiento? tipo)
        {
            var data = movStore.LoadAll().AsEnumerable();
            if (desde.HasValue) data = data.Where(m => m.Fecha.Date >= desde.Value.Date);
            if (hasta.HasValue) data = data.Where(m => m.Fecha.Date <= hasta.Value.Date);
            if (tipo.HasValue)  data = data.Where(m => m.Tipo == tipo.Value);

            var lista = data.OrderBy(m => m.Fecha).ToList();
            using var sw = new StreamWriter(csvPath, false, System.Text.Encoding.UTF8);
            sw.WriteLine("Fecha;Tipo;ProductoId;ProductoNombre;Cantidad;StockAntes;StockDespues;PrecioUnitario;Total;Notas");
            foreach (var m in lista)
            {
                var nombre = m.ProductoNombre.Replace("\"", "\"\"");
                sw.WriteLine($"{m.Fecha:dd/MM/yyyy HH:mm};{m.Tipo};{m.ProductoId};\"{nombre}\";{(m.Cantidad?.ToString() ?? "")};{m.StockAntes};{m.StockDespues};{m.PrecioUnitario:F2};{(m.Total?.ToString("F2") ?? "")};\"{(m.Notas ?? "").Replace("\"", "\"\"")}\"");
            }
            Console.WriteLine($"📄 Movimientos CSV generado en: {csvPath} (filtrados: {lista.Count})");
        }

        // 9) Filtrar historial y exportar
        static void FiltrarYExportarHistorial(MovimientoStore movStore, string csvPath)
        {
            Console.WriteLine("== Filtros de historial ==");
            var d1 = Input.ReadDateOptional("Fecha desde (dd/MM/yyyy) [ENTER omite, 'x' cancela]: ");
            if (d1.cancel) { Console.WriteLine("Operación cancelada."); return; }
            var d2 = Input.ReadDateOptional("Fecha hasta (dd/MM/yyyy) [ENTER omite, 'x' cancela]: ");
            if (d2.cancel) { Console.WriteLine("Operación cancelada."); return; }

            Console.WriteLine("\nTipo de movimiento (ENTER omite, 'x' cancela):");
            foreach (var t in Enum.GetValues(typeof(TipoMovimiento)).Cast<TipoMovimiento>())
                Console.WriteLine($"  {(int)t}. {t}");
            Console.Write("Opción: ");
            var s = Console.ReadLine();
            if (s?.Trim().Equals("x", StringComparison.OrdinalIgnoreCase) == true) { Console.WriteLine("Operación cancelada."); return; }
            TipoMovimiento? tipo = null;
            if (!string.IsNullOrWhiteSpace(s) && int.TryParse(s, out var n) && Enum.IsDefined(typeof(TipoMovimiento), n))
                tipo = (TipoMovimiento)n;

            // Mostrar resultado en pantalla
            var data = movStore.LoadAll().AsEnumerable();
            if (d1.value.HasValue) data = data.Where(m => m.Fecha.Date >= d1.value.Value.Date);
            if (d2.value.HasValue) data = data.Where(m => m.Fecha.Date <= d2.value.Value.Date);
            if (tipo.HasValue)     data = data.Where(m => m.Tipo == tipo.Value);

            var lista = data.OrderByDescending(m => m.Fecha).ToList();

            Console.WriteLine($"\nResultados: {lista.Count}\n");
            foreach (var m in lista.Take(100)) // mostramos hasta 100
            {
                var cantTxt = m.Cantidad.HasValue ? $" | Cant: {m.Cantidad}" : "";
                var totalTxt = m.Total.HasValue ? $" | Total: ${m.Total.Value:F2}" : "";
                Console.WriteLine($"{m.Fecha:dd/MM/yyyy HH:mm} | {m.Tipo,-12} | [{m.ProductoId}] {m.ProductoNombre} | " +
                                  $"Stock: {m.StockAntes}→{m.StockDespues} | Precio: ${m.PrecioUnitario:F2}{cantTxt}{totalTxt}");
            }
            if (lista.Count > 100) Console.WriteLine("... (resultado truncado a 100 filas en pantalla)");

            // Exportar filtrado
            if (Confirmar("\n¿Exportar este resultado filtrado a CSV?"))
            {
                ExportarHistorialCsv(movStore, csvPath, d1.value, d2.value, tipo);
            }
            else
            {
                Console.WriteLine("OK, no se exportó el CSV.");
            }
        }

        static Categoria? ElegirCategoriaOpcional(Categoria actual)
        {
            Console.WriteLine("Categoría (ENTER para mantener actual, 'x' cancela):");
            foreach (var v in Enum.GetValues(typeof(Categoria)).Cast<Categoria>())
                Console.WriteLine($"  {(int)v}. {v}");
            Console.Write("Opción: ");
            var s = Console.ReadLine();
            if (s?.Trim().Equals("x", StringComparison.OrdinalIgnoreCase) == true) return null;
            if (string.IsNullOrWhiteSpace(s)) return actual;
            if (int.TryParse(s, out int n) && Enum.GetValues(typeof(Categoria)).Cast<Categoria>().Any(v => (int)v == n))
                return (Categoria)n;
            Console.WriteLine("Entrada inválida: se conservará la categoría actual.");
            return actual;
        }

        static string Trunc(string s, int len) => s.Length <= len ? s : s.Substring(0, len - 1) + "…";
    }
}
