# NeoStock - Sistema de Gestión de Inventario 📦

![C#](https://img.shields.io/badge/C%23-%23239120.svg?style=flat-square&logo=c-sharp&logoColor=white)
![.NET](https://img.shields.io/badge/.NET-5C2D91?style=flat-square&logo=.net&logoColor=white)
![JSON](https://img.shields.io/badge/JSON-000000?style=flat-square&logo=json&logoColor=white)

**NeoStock** es una aplicación de consola robusta desarrollada en **C#** para la gestión integral de inventarios en tiendas de electrónica. Este proyecto fue diseñado para simular un sistema de control real, priorizando la integridad de los datos, la trazabilidad de los movimientos y la facilidad de uso para el usuario final.

---

## 🚀 Funcionalidades Principales

El sistema ofrece una solución completa para el ciclo de vida del producto:

* **Gestión de Inventario (CRUD):** Registro de nuevos productos con validaciones de nombre, categoría, precio y stock inicial [cite: uploaded:Proyecto_Final_C#-20260415T152609Z-3-001/Proyecto_Final_C#/Program.cs].
* **Control de Stock Automatizado:** Actualización en tiempo real tras operaciones de venta o reposición [cite: uploaded:Proyecto_Final_C#-20260415T152609Z-3-001/Proyecto_Final_C#/Program.cs].
* **Sistema de Alertas:** Identificación inteligente de productos por debajo del umbral de stock mínimo para sugerencias de reposición [cite: uploaded:Proyecto_Final_C#-20260415T152609Z-3-001/Proyecto_Final_C#/Program.cs].
* **Auditoría de Movimientos:** Historial detallado que registra altas, ventas, reposiciones y modificaciones, permitiendo un seguimiento total de la actividad [cite: uploaded:Proyecto_Final_C#-20260415T152609Z-3-001/Proyecto_Final_C#/Program.cs].
* **Exportación de Datos:** Capacidad de generar reportes detallados tanto del inventario actual como del historial de movimientos en formato **CSV** [cite: uploaded:Proyecto_Final_C#-20260415T152609Z-3-001/Proyecto_Final_C#/Program.cs].
* **Persistencia Robusta:** Los datos se almacenan en archivos JSON locales, incluyendo un sistema de **backups automáticos** para prevenir la pérdida de información [cite: uploaded:Proyecto_Final_C#-20260415T152609Z-3-001/Proyecto_Final_C#/Program.cs].

---

## 🛠️ Stack Tecnológico

* **Lenguaje:** C# (.NET)
* **Persistencia:** JSON (`System.Text.Json`)
* **Consultas:** LINQ para filtrado avanzado por nombre y categoría.
* **Formato de Reportes:** CSV.

---

## 📁 Estructura del Proyecto

El código sigue una arquitectura modular y limpia para facilitar su mantenimiento:

* **Dominio:** Clases `Producto` y `Movimiento` que definen las entidades del sistema.
* **Servicios:** `InventarioService` centraliza la lógica de negocio (ventas, reposiciones, validaciones).
* **Persistencia:** `InventarioFileStore` y `MovimientoStore` gestionan la lectura/escritura de archivos y copias de seguridad.
* **Interfaz (CLI):** Clase `Program` e `Input` para una interacción fluida y validada con el usuario.

---

## 💻 Instalación y Ejecución

1.  **Requisitos:** Tener instalado el SDK de .NET (versión 9.0 recomendada).
2.  **Clonar el repositorio:**
    ```bash
    git clone https://github.com/tu-usuario/NeoStock.git
    ```
3.  **Compilar y Ejecutar:**
    ```bash
    dotnet run
    ```

---

## ✍️ Autor

**Jorge Exequiel Lazarte**
*Proyecto Final de Programación 2 - Universidad Tecnológica Nacional (UTN).*
