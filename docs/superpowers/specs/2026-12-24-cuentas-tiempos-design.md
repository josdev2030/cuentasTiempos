# Cuentas Tiempos: diseño

**Para qué:** quien vende tiempos recibe jugadas por WhatsApp y algunos clientes pagan después. Necesita ver al instante cuánto debe cada uno para decidir si le sigue anotando.

## Qué hace
- **Clientes:** número, nombre, teléfono, nota y límite de deuda opcional. La lista muestra el saldo, se puede buscar y se ordena por deuda, nombre, número, último movimiento o a mano ("Mi orden"). El orden elegido queda guardado.
- **Movimientos**, con fecha y nota:
  - Jugada: sorteo (de una lista global editable; al inicio mediodía, tarde y noche) y monto total (sin los números jugados). Aumenta la deuda. Se pueden anotar varias seguidas con monto y Enter; cada una queda como jugada aparte.
  - Premio: monto **escrito a mano**. Baja la deuda.
  - Abono: SINPE o efectivo. Baja la deuda.
  - Pago al cliente: lo que se le entrega de sus premios. Baja su saldo a favor.
- **Saldo** = jugadas − premios − abonos + pagos al cliente. Positivo: debe. Negativo: a favor.
- **Aviso:** rojo si la deuda supera el límite. Avisa, no bloquea.
- **Estado de cuenta:** movimientos con saldo acumulado y botón para copiar un resumen para WhatsApp.
- **Colores:** verde lo que entra para quien vende (jugadas y abonos), rojo lo que sale (premios y pagos al cliente).
- **Errores:** un movimiento se anula, queda visible y no cuenta.

## Qué no hace
Leer WhatsApp, calcular premios, guardar resultados de sorteos, usar internet, manejar varios usuarios.

## Enfoques
1. **.NET con Avalonia (elegido por el usuario el 25/12/2026):** un .exe de unos 21 MB, sin instalar; corre en Windows y Mac.
2. Electron: fue la primera versión, unos 100 MB. Se quitó; queda en el historial de git.
3. Página HTML suelta: los datos quedarían en el navegador y se pueden borrar.

## Decisiones del desarrollador (no confirmadas por el usuario)
- Windows de 64 bits, colones enteros, jugadas de tiempos de Costa Rica.
- Datos en `CuentasTiempos-datos/datos.json` junto al .exe; una copia diaria, se conservan 30.
- Si el archivo de datos está dañado, la app avisa y no lo sobrescribe.
