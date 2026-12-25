# Cuentas Tiempos: plan de implementación

> Plan de la primera versión (Electron). La versión actual está en `app/` (.NET + Avalonia), con las mismas reglas.

**Objetivo:** app portable de Windows para llevar jugadas, premios, abonos y saldos por cliente.

**Arquitectura:** `cuentas.js` tiene la lógica pura y la usan tanto las pantallas como las pruebas. `almacen.js` guarda el JSON desde el proceso principal. La interfaz es HTML/CSS/JS sin framework y habla con el almacén por un preload aislado.

**Tecnología:** Electron, electron-builder (`portable`, x64), `node --test`.

**Diseño:** [2026-12-24-cuentas-tiempos-design.md](../specs/2026-12-24-cuentas-tiempos-design.md)

## Restricciones
- Sin internet ni dependencias en tiempo de ejecución. Colones enteros. Textos en español.
- Datos en `CuentasTiempos-datos/datos.json` junto al .exe; una copia diaria, 30 conservadas.

## Casos delicados (cada uno con prueba)
1. Montos escritos como `5.000`, `5,000` o `₡5 000` valen 5000; vacío, cero, negativo o texto se rechaza.
2. Número `7` se guarda como `07`; `100` o letras se rechazan.
3. Archivo dañado: avisa y no se sobrescribe.
4. Movimientos anulados no cuentan en el saldo.
5. Nombres con HTML se muestran como texto.

## Tareas
- [ ] **1. Lógica** (`src/cuentas.js`, `test/cuentas.test.js`): `leerMonto(texto) -> number|null`, `leerNumero(texto) -> string|null`, `saldo(movs) -> number`, `estado(saldo, limite) -> 'favor'|'cero'|'debe'|'pasado'`, `conAcumulado(movs)`, `resumen(cliente, movs) -> string`.
- [ ] **2. Almacén** (`src/almacen.js`, `test/almacen.test.js`): `crearAlmacen(carpeta) -> {cargar(), guardar(datos)}`; escribe a un temporal y renombra.
- [ ] **3. Ventana y pantallas** (`src/main.js`, `src/preload.js`, `src/index.html`, `src/app.js`, `src/estilos.css`): lista, estado de cuenta y formularios.
- [ ] **4. Verificación:** abrir la app real y recorrer cliente, jugada, premio, abono, anular y reabrir.
- [ ] **5. Paquete:** `npm run dist` produce `dist/CuentasTiempos.exe`.
