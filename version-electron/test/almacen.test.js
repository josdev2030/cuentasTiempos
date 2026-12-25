const test = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const os = require('node:os')
const path = require('node:path')
const { crearAlmacen } = require('../src/almacen.js')

const nueva = () => path.join(fs.mkdtempSync(path.join(os.tmpdir(), 'cuentas-')), 'datos')
const datos = nombre => ({ version: 1, clientes: [{ id: '1', nombre }], movimientos: [] })

test('empieza vacio, guarda y recupera', () => {
  const c = nueva()
  const a = crearAlmacen(c)
  assert.deepEqual(a.cargar(), { version: 1, clientes: [], movimientos: [] })
  a.guardar(datos('Ana'))
  assert.equal(crearAlmacen(c).cargar().clientes[0].nombre, 'Ana')
})
test('un archivo dañado avisa y no se sobrescribe', () => {
  const c = nueva()
  fs.mkdirSync(c, { recursive: true })
  const f = path.join(c, 'datos.json')
  for (const malo of ['{roto', '{}', 'null']) {
    fs.writeFileSync(f, malo)
    const a = crearAlmacen(c)
    assert.throws(() => a.cargar(), /dañado/)
    assert.throws(() => a.guardar(datos('X')))
    assert.equal(fs.readFileSync(f, 'utf8'), malo)
  }
})
test('una copia por dia, maximo 30', () => {
  const c = nueva()
  let dia = 0
  const a = crearAlmacen(c, () => new Date(2026, 0, 1 + dia))
  a.cargar()
  for (; dia < 40; dia++) { a.guardar(datos('d' + dia)); a.guardar(datos('d' + dia)) }
  const copias = fs.readdirSync(path.join(c, 'copias')).sort()
  assert.equal(copias.length, 30)
  assert.equal(copias.at(-1), 'datos-2026-02-09.json')
})
test('si falta datos.json pero hay copias, avisa en vez de empezar vacio', () => {
  const c = nueva()
  const a = crearAlmacen(c)
  a.cargar(); a.guardar(datos('Ana')); a.guardar(datos('Ana'))
  fs.rmSync(path.join(c, 'datos.json'))
  assert.throws(() => crearAlmacen(c).cargar(), /copias/)
})
