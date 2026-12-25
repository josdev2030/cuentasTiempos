// Lógica de cuentas. La usan la interfaz (window.Cuentas) y las pruebas (require).
(function (raiz) {
  // Positivo aumenta lo que debe el cliente; negativo lo baja.
  const SIGNO = { jugada: 1, premio: -1, abono: -1, pago: 1 }
  const NOMBRE = { jugada: 'Jugada', premio: 'Premio', abono: 'Abono', pago: 'Pago al cliente' }
  const MAX_RESUMEN = 15

  function leerMonto (texto) {
    const t = String(texto).replace(/[₡\s]/g, '')
    if (!/^(\d{1,10}|\d{1,3}([.,]\d{3}){1,3})$/.test(t)) return null
    const n = Number(t.replace(/[.,]/g, ''))
    return n > 0 && n <= 9999999999 ? n : null
  }

  function leerNumero (texto) {
    const t = String(texto).trim()
    return /^\d{1,2}$/.test(t) ? t.padStart(2, '0') : null
  }

  const colones = n => '₡' + String(Math.abs(n)).replace(/\B(?=(\d{3})+$)/g, '.')
  const efecto = m => m.anulado ? 0 : SIGNO[m.tipo] * m.monto
  const saldo = movs => movs.reduce((s, m) => s + efecto(m), 0)

  function estado (s, limite) {
    if (s < 0) return 'favor'
    if (s === 0) return 'cero'
    return limite != null && s > limite ? 'pasado' : 'debe'
  }

  function saldoTexto (s) {
    if (s === 0) return 'al día'
    return (s > 0 ? 'debe ' : 'a favor ') + colones(s)
  }

  function conAcumulado (movs) {
    let acumulado = 0
    return [...movs]
      .sort((a, b) => a.fecha.localeCompare(b.fecha) || a.creado - b.creado)
      .map(m => ({ ...m, acumulado: (acumulado += efecto(m)) }))
  }

  const fechaCorta = f => f.split('-').reverse().join('/')

  function detalle (m) {
    const partes = []
    if (m.sorteo) partes.push(m.sorteo)
    if (m.lineas) partes.push(m.lineas.map(l => `${l.numero} con ${colones(l.monto)}`).join(', '))
    if (m.metodo) partes.push(m.metodo)
    if (m.nota) partes.push(m.nota)
    return partes.join(' · ')
  }

  function resumen (cliente, movs) {
    const vivos = conAcumulado(movs.filter(m => !m.anulado))
    const ultimos = vivos.slice(-MAX_RESUMEN)
    const lineas = [`Estado de cuenta: ${cliente.nombre}`, '']
    if (vivos.length > ultimos.length) {
      lineas.push('Saldo anterior: ' + saldoTexto(vivos[vivos.length - ultimos.length - 1].acumulado))
    }
    for (const m of ultimos) {
      const d = detalle(m)
      lineas.push(`${fechaCorta(m.fecha)} ${NOMBRE[m.tipo]} ${colones(m.monto)}${d ? ` (${d})` : ''}`)
    }
    const total = saldoTexto(saldo(movs))
    lineas.push('', `*${total[0].toUpperCase()}${total.slice(1)}*`)
    return lineas.join('\n')
  }

  const api = { NOMBRE, SIGNO, leerMonto, leerNumero, colones, saldo, estado, saldoTexto, conAcumulado, fechaCorta, detalle, resumen }
  if (typeof module !== 'undefined') module.exports = api
  else raiz.Cuentas = api
})(globalThis)
