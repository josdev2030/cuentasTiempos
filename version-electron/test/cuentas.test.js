const test = require('node:test')
const assert = require('node:assert/strict')
const C = require('../src/cuentas.js')

const mov = (tipo, monto, extra = {}) => ({ id: tipo + monto, tipo, monto, fecha: '2026-12-24', creado: 1, ...extra })

test('leerMonto entiende las formas comunes de escribir colones', () => {
  for (const t of ['5000', '5.000', '5,000', '₡5 000', ' 5000 ']) assert.equal(C.leerMonto(t), 5000, t)
  assert.equal(C.leerMonto('1.250.000'), 1250000)
})
test('leerMonto rechaza lo dudoso', () => {
  for (const t of ['', '0', '-500', 'abc', '5.00', '50.5', '5.0000', '99999999999']) assert.equal(C.leerMonto(t), null, t)
})
test('leerNumero normaliza de 00 a 99', () => {
  assert.equal(C.leerNumero('7'), '07')
  assert.equal(C.leerNumero('00'), '00')
  for (const t of ['100', '', 'a', '-1']) assert.equal(C.leerNumero(t), null, t)
})
test('saldo: jugadas menos premios menos abonos mas pagos al cliente', () => {
  assert.equal(C.saldo([mov('jugada', 5000), mov('premio', 42500)]), -37500)
  assert.equal(C.saldo([mov('jugada', 5000), mov('premio', 42500), mov('pago', 37500)]), 0)
  assert.equal(C.saldo([mov('jugada', 5000), mov('abono', 2000)]), 3000)
})
test('los anulados no cuentan', () => {
  const movs = [mov('jugada', 5000), mov('jugada', 9000, { anulado: true })]
  assert.equal(C.saldo(movs), 5000)
  assert.ok(!C.resumen({ nombre: 'Ana' }, movs).includes('9.000'))
})
test('estado: en el limite no se ha pasado', () => {
  assert.equal(C.estado(5000, 5000), 'debe')
  assert.equal(C.estado(5001, 5000), 'pasado')
  assert.equal(C.estado(5000, null), 'debe')
  assert.equal(C.estado(0, 5000), 'cero')
  assert.equal(C.estado(-1, 5000), 'favor')
})
test('conAcumulado ordena por fecha aunque se anoten despues', () => {
  const r = C.conAcumulado([
    mov('abono', 1000, { creado: 1 }),
    mov('jugada', 3000, { fecha: '2026-12-20', creado: 2 })
  ])
  assert.deepEqual(r.map(m => m.acumulado), [3000, 2000])
})
test('resumen dice cuanto debe y conserva el saldo anterior', () => {
  const muchos = Array.from({ length: 20 }, (_, i) => mov('jugada', 1000, { creado: i }))
  const t = C.resumen({ nombre: 'María' }, muchos)
  assert.match(t, /María/)
  assert.match(t, /Saldo anterior: debe ₡5\.000/)
  assert.match(t, /Debe ₡20\.000/)
})
