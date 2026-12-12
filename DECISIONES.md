# Registro de decisiones — DS-FS-20261119-7lzn
Inicio: 2026-12-12 14:03:56 · Fin de la Parte 1: <hora> · Fin: <hora>

## Supuestos
| # | Supuesto | Por qué lo asumí | Qué cambiaría si es falso |
|---|---|---|---|
| S-01 | Los lotes LE-07 a LE-48 se generan como datos sintéticos, con áreas que suman 196 ha junto con LE-01 a LE-06. | El enunciado indica 48 lotes y 196 ha, pero solo detalla 6. | Se cargarían las áreas reales desde el maestro de lotes; la lógica no cambia. |
| S-02 | La zona horaria de negocio es `America/Bogota` (UTC-5, sin horario de verano) y los días de carencia se cuentan en días calendario de esa zona. | El glosario define la carencia en días calendario y los datos están en hora de Colombia. | Si hubiera fincas en otra zona, la zona se volvería atributo de la finca. |
| S-03 | La regla "no futura y como máximo 72 h antes del registro" aplica solo al POST, no a los datos iniciales de la sección 4.1. | Los datos iniciales son históricos (p. ej., 2026-10-25) y deben cargarse para calcular estados. | Habría que rechazar la carga histórica, lo que haría imposible reproducir el escenario de prueba. |
| S-04 | Una dosis por hectárea igual a la máxima es válida; solo la estrictamente mayor bloquea el lote. | El glosario dice "mayor que la máxima". | Cambiaría el operador de comparación y los casos borde de prueba. |
| S-05 | Con carencia de 0 días, la cosecha está permitida desde las 00:00 del mismo día de la aplicación, sujeta al período de reingreso. | Aplicación directa de la regla de días calendario del glosario. | Cambiaría el cálculo de `cosecha_desde` para FUN-01 y FER-01. |
| S-06 | La fecha desde la que se puede cosechar es el máximo entre el fin de la carencia y el fin del reingreso, sobre todas las aplicaciones del lote. | El glosario exige cumplir carencia y reingreso de todas las aplicaciones. | El determinante podría elegirse de otra forma. |

## Decisiones
### D-01 Stack tecnológico alineado con IAS
- **Tema:** stack
- **Contexto:** La tecnología es libre entre las aprobadas por IAS y debe ejecutarse localmente; la solución será sustentada y extendida por otros desarrolladores de la empresa.
- **Alternativas consideradas:**
  - .NET 8 Web API + React 18/Vite/TypeScript: es el stack de los proyectos actuales de IAS (CreacionItems, PasaporteBioseguridad, PortalCapacitaciones); el equipo lo conoce. Contra: más ceremonia que un stack de script.
  - Node.js (Express/Nest) full TypeScript: permite compartir esquemas de validación entre cliente y servidor. Contra: se aleja del stack de backend de la empresa y aumenta el costo de mantenimiento para el equipo.
- **Decisión:** .NET 8 (ASP.NET Core) para la API y React 18 + Vite + TypeScript para el cliente.
- **Por qué:** Mantenibilidad: quien extienda el corte (GUIA-EXTENSION.md) trabajará sobre el stack que ya usa la empresa.
- **Consecuencias y trade-offs:** Las reglas de validación se duplican en C# y TypeScript; se mitiga con una tabla única de reglas documentada y pruebas en ambas capas.
- **Dónde se ve:** `server/`, `client/`.

## Lo que dejé fuera y por qué

## Si tuviera más tiempo
