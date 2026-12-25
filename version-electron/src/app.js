const C = window.Cuentas
const $ = id => document.getElementById(id)
const SORTEOS = ['Mediodía', 'Tarde', 'Noche']
const ETIQUETA = { favor: 'A favor', cero: 'Al día', debe: 'Debe', pasado: 'Pasó su límite' }

let datos = null
let elegido = null

// ---------- utilidades ----------
// Los textos entran siempre como texto, nunca como HTML.
function el (etiqueta, props = {}, ...hijos) {
  const nodo = document.createElement(etiqueta)
  for (const [k, v] of Object.entries(props)) {
    if (k.startsWith('on')) nodo.addEventListener(k.slice(2), v)
    else if (k in nodo && k !== 'list') nodo[k] = v
    else nodo.setAttribute(k, v)
  }
  nodo.append(...hijos.flat().filter(h => h != null && h !== false))
  return nodo
}

function hoy () {
  const d = new Date()
  return [d.getFullYear(), String(d.getMonth() + 1).padStart(2, '0'), String(d.getDate()).padStart(2, '0')].join('-')
}

const movsDe = id => datos.movimientos.filter(m => m.clienteId === id)
const saldoDe = id => C.saldo(movsDe(id))

let relojAviso
function avisar (texto, malo = false) {
  const a = $('aviso')
  a.textContent = texto
  a.className = 'visible' + (malo ? ' malo' : '')
  clearTimeout(relojAviso)
  relojAviso = setTimeout(() => { a.className = '' }, malo ? 8000 : 2500)
}

// Primero se guarda en disco; la pantalla cambia solo si se guardó.
async function guardar (nuevos, mensaje) {
  const r = await window.escritorio.guardar(nuevos)
  if (!r.ok) {
    avisar('No se pudo guardar: ' + r.error, true)
    return false
  }
  datos = nuevos
  pintar()
  avisar(mensaje)
  return true
}

// ---------- formularios ----------
function campo (texto, control, ayuda) {
  return el('label', { className: 'campo' }, el('span', {}, texto), control, ayuda && el('small', {}, ayuda))
}

// alGuardar devuelve un texto de error, o nada si salió bien.
function abrirFormulario (titulo, contenido, boton, alGuardar, peligro = false) {
  const d = $('dialogo')
  const error = el('p', { className: 'error', role: 'alert' })
  let ocupado = false
  const form = el('form', {
    noValidate: true,
    onsubmit: async e => {
      e.preventDefault()
      if (ocupado) return
      ocupado = true
      try {
        const mal = await alGuardar()
        error.textContent = mal || ''
        if (!mal) d.close()
      } finally { ocupado = false }
    }
  },
  el('h2', {}, titulo), contenido, error,
  el('div', { className: 'acciones' },
    el('button', { type: 'button', onclick: () => d.close() }, 'Cancelar'),
    el('button', { type: 'submit', className: peligro ? 'peligro' : 'principal' }, boton)))
  d.replaceChildren(form)
  d.showModal()
  d.querySelector('[data-foco]')?.focus()
}

function formCliente (cliente) {
  const siguiente = Math.max(0, ...datos.clientes.map(c => c.numero)) + 1
  const numero = el('input', { value: String(cliente?.numero ?? siguiente), inputMode: 'numeric' })
  const nombre = el('input', { value: cliente?.nombre ?? '', maxLength: 80, 'data-foco': '' })
  const telefono = el('input', { value: cliente?.telefono ?? '', maxLength: 30 })
  const limite = el('input', { value: cliente?.limite ? C.colones(cliente.limite) : '', inputMode: 'numeric' })
  const nota = el('input', { value: cliente?.nota ?? '', maxLength: 200 })
  abrirFormulario(cliente ? 'Editar cliente' : 'Nuevo cliente', [
    el('div', { className: 'fila' }, campo('Número', numero), campo('Nombre', nombre)),
    campo('Teléfono', telefono),
    campo('Límite de deuda', limite, 'Opcional. Si debe más que esto, sale en rojo.'),
    campo('Nota', nota)
  ], 'Guardar cliente', async () => {
    const n = Number(numero.value.trim())
    if (!Number.isInteger(n) || n < 1) return 'El número de cliente debe ser 1 o mayor.'
    if (datos.clientes.some(c => c.numero === n && c.id !== cliente?.id)) return `Ya hay un cliente con el número ${n}.`
    if (!nombre.value.trim()) return 'Escribe el nombre.'
    const tope = limite.value.trim() ? C.leerMonto(limite.value) : null
    if (limite.value.trim() && tope === null) return 'El límite no se entiende. Ejemplo: 10.000'
    const nuevo = {
      id: cliente?.id ?? crypto.randomUUID(),
      numero: n,
      nombre: nombre.value.trim(),
      telefono: telefono.value.trim(),
      nota: nota.value.trim(),
      limite: tope
    }
    const clientes = cliente ? datos.clientes.map(c => c.id === nuevo.id ? nuevo : c) : [...datos.clientes, nuevo]
    const antes = elegido
    elegido = nuevo.id
    if (!await guardar({ ...datos, clientes }, 'Cliente guardado')) {
      elegido = antes
      return 'No se guardó. Revisa que la carpeta del programa permita escribir.'
    }
  })
}

const MOVIMIENTO = {
  jugada: { titulo: 'Anotar jugada', boton: 'Guardar jugada' },
  premio: { titulo: 'Anotar premio', boton: 'Guardar premio', monto: 'Cuánto pegó' },
  abono: { titulo: 'Anotar abono', boton: 'Guardar abono', monto: 'Cuánto abonó el cliente' },
  pago: { titulo: 'Pagarle al cliente', boton: 'Guardar pago', monto: 'Cuánto se le entregó' }
}

function formMovimiento (cliente, tipo) {
  const def = MOVIMIENTO[tipo]
  const actual = saldoDe(cliente.id)
  const fecha = el('input', { type: 'date', value: hoy() })
  const nota = el('input', { maxLength: 200 })
  const h = new Date().getHours()
  const opciones = (lista, valor) => {
    const s = el('select', {}, lista.map(o => el('option', { value: o }, o)))
    s.value = valor
    return s
  }
  const sorteo = opciones(SORTEOS, h < 13 ? 'Mediodía' : h < 17 ? 'Tarde' : 'Noche')
  const metodo = opciones(['SINPE', 'Efectivo', 'Otro'], 'SINPE')
  const queda = el('p', { className: 'queda' })
  const monto = el('input', { inputMode: 'numeric', 'data-foco': '', oninput: calcular })
  const lineas = el('div', { className: 'lineas' })

  function leerLineas () {
    return [...lineas.children]
      .map(f => [...f.querySelectorAll('input')].map(i => i.value.trim()))
      .filter(([n, m]) => n || m)
      .map(([n, m]) => ({ numero: C.leerNumero(n), monto: C.leerMonto(m), texto: `${n || '(sin número)'} con ${m || '(sin monto)'}` }))
  }

  function total () {
    return tipo === 'jugada'
      ? leerLineas().reduce((s, l) => s + (l.monto ?? 0), 0)
      : C.leerMonto(monto.value) ?? 0
  }

  function calcular () {
    const t = total()
    const nuevo = actual + C.SIGNO[tipo] * t
    const est = C.estado(nuevo, cliente.limite)
    queda.className = 'queda ' + est
    queda.replaceChildren(
      tipo === 'jugada' ? `Total de la jugada: ${C.colones(t)}. ` : '',
      `${t ? 'Quedaría' : 'Ahora'}: `, el('strong', {}, C.saldoTexto(nuevo)),
      est === 'pasado' ? `. Pasa su límite de ${C.colones(cliente.limite)}.` : '')
  }

  function agregarLinea (enfocar) {
    const n = el('input', { placeholder: '00', maxLength: 2, inputMode: 'numeric', 'aria-label': 'Número jugado' })
    const m = el('input', { placeholder: 'Monto', inputMode: 'numeric', 'aria-label': 'Monto', oninput: calcular })
    n.addEventListener('keydown', e => {
      if (e.key !== 'Enter' || !n.value.trim()) return // Enter en un número vacío guarda la jugada
      e.preventDefault()
      m.focus()
    })
    m.addEventListener('keydown', e => {
      if (e.key !== 'Enter') return
      e.preventDefault()
      const sig = fila.nextElementSibling
      if (sig) sig.querySelector('input').focus()
      else agregarLinea(true)
    })
    const fila = el('div', { className: 'linea' }, n, m,
      el('button', {
        type: 'button',
        className: 'enlace',
        onclick: () => {
          fila.remove()
          if (!lineas.children.length) agregarLinea(true)
          calcular()
        }
      }, 'Quitar'))
    lineas.append(fila)
    if (enfocar) n.focus()
  }

  const cuerpo = [el('p', { className: 'quien' }, `${cliente.numero} · ${cliente.nombre}`)]
  if (tipo === 'jugada') {
    agregarLinea()
    lineas.querySelector('input').setAttribute('data-foco', '')
    cuerpo.push(
      el('div', { className: 'fila pareja' }, campo('Fecha', fecha), campo('Sorteo', sorteo)),
      el('div', { className: 'campo' }, el('span', {}, 'Números'), lineas,
        el('button', { type: 'button', className: 'enlace', onclick: () => agregarLinea(true) }, 'Agregar otro número')))
  } else {
    cuerpo.push(campo(def.monto, monto), campo('Fecha', fecha))
    if (tipo === 'premio') cuerpo.push(campo('Sorteo', sorteo))
    else cuerpo.push(campo('Forma de pago', metodo))
  }
  cuerpo.push(campo('Nota (opcional)', nota), queda)
  calcular()

  abrirFormulario(def.titulo, cuerpo, def.boton, async () => {
    if (!fecha.value) return 'Elige la fecha.'
    const mov = {
      id: crypto.randomUUID(),
      clienteId: cliente.id,
      tipo,
      fecha: fecha.value,
      creado: Date.now(),
      nota: nota.value.trim()
    }
    if (tipo === 'jugada') {
      const ls = leerLineas()
      if (!ls.length) return 'Anota al menos un número con su monto.'
      const mala = ls.find(l => l.numero === null || l.monto === null)
      if (mala) return `Revisa esta línea: ${mala.texto}. El número va de 00 a 99.`
      mov.lineas = ls.map(({ numero, monto }) => ({ numero, monto }))
      mov.monto = total()
    } else {
      mov.monto = C.leerMonto(monto.value)
      if (mov.monto === null) return 'El monto no se entiende. Ejemplo: 5.000'
    }
    if (tipo === 'jugada' || tipo === 'premio') mov.sorteo = sorteo.value
    else mov.metodo = metodo.value
    if (!await guardar({ ...datos, movimientos: [...datos.movimientos, mov] }, `${C.NOMBRE[tipo]} por ${C.colones(mov.monto)} guardado`)) {
      return 'No se guardó. Revisa que la carpeta del programa permita escribir.'
    }
  })
}

function anular (m) {
  abrirFormulario('Anular movimiento', [
    el('p', {}, `${C.NOMBRE[m.tipo]} de ${C.colones(m.monto)} del ${C.fechaCorta(m.fecha)}.`),
    el('p', {}, 'Dejará de contar en el saldo, pero seguirá visible y tachado.')
  ], 'Anular', async () => {
    const movimientos = datos.movimientos.map(x => x.id === m.id ? { ...x, anulado: true } : x)
    if (!await guardar({ ...datos, movimientos }, 'Movimiento anulado')) return 'No se pudo guardar.'
  }, true)
}

function borrarCliente (c) {
  abrirFormulario('Borrar cliente', el('p', {}, `Se borrará a ${c.nombre}. No tiene movimientos.`), 'Borrar', async () => {
    if (!await guardar({ ...datos, clientes: datos.clientes.filter(x => x.id !== c.id) }, 'Cliente borrado')) return 'No se pudo guardar.'
  }, true)
}

// ---------- pantallas ----------
function pintarLista () {
  const limpio = t => t.toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '')
  const q = limpio($('buscar').value.trim())
  const conSaldo = datos.clientes.map(c => ({ c, s: saldoDe(c.id) }))
  const suma = f => conSaldo.reduce((t, x) => t + (f(x.s) ? Math.abs(x.s) : 0), 0)
  $('totales').replaceChildren(
    el('div', {}, el('span', {}, 'Te deben'), el('strong', { className: 'debe' }, C.colones(suma(s => s > 0)))),
    el('div', {}, el('span', {}, 'Debes a clientes'), el('strong', { className: 'favor' }, C.colones(suma(s => s < 0)))))

  const filas = conSaldo
    .filter(({ c }) => !q || limpio(`${c.numero} ${c.nombre} ${c.telefono}`).includes(q))
    .sort((a, b) => b.s - a.s || a.c.numero - b.c.numero)
    .map(({ c, s }) => {
      const est = C.estado(s, c.limite)
      return el('button', {
        className: 'cliente ' + est,
        'aria-current': String(c.id === elegido),
        onclick: () => { elegido = c.id; pintar() }
      },
      el('span', { className: 'num' }, String(c.numero)),
      el('span', { className: 'nombre' }, c.nombre),
      el('span', { className: 'saldo' }, el('b', {}, C.colones(s)), el('small', {}, ETIQUETA[est])))
    })
  $('lista').replaceChildren(...(filas.length ? filas : [el('p', { className: 'vacio' }, q ? 'Ningún cliente coincide.' : 'Todavía no hay clientes.')]))
}

function pintarCuenta () {
  const c = datos.clientes.find(x => x.id === elegido)
  if (!c) {
    $('cuenta').replaceChildren(el('div', { className: 'inicio' },
      el('h1', {}, datos.clientes.length ? 'Elige un cliente' : 'Agrega tu primer cliente'),
      el('p', {}, datos.clientes.length
        ? 'Aquí verás lo que jugó, lo que pegó y lo que ha abonado.'
        : 'Después podrás anotarle jugadas, premios y abonos.')))
    return
  }
  const movs = movsDe(c.id)
  const s = C.saldo(movs)
  const est = C.estado(s, c.limite)
  const accion = (tipo, texto, clase = '') => el('button', { className: clase, onclick: () => formMovimiento(c, tipo) }, texto)

  const filas = C.conAcumulado(movs).reverse().map(m => el('tr', { className: m.anulado ? 'anulado' : '' },
    el('td', {}, C.fechaCorta(m.fecha)),
    el('td', {}, el('b', {}, C.NOMBRE[m.tipo]), el('div', { className: 'detalle' }, C.detalle(m))),
    el('td', { className: 'der ' + (C.SIGNO[m.tipo] > 0 ? 'mas' : 'menos') }, (C.SIGNO[m.tipo] > 0 ? '+' : '−') + C.colones(m.monto)),
    el('td', { className: 'der' }, m.anulado ? 'Anulado' : C.saldoTexto(m.acumulado)),
    el('td', { className: 'der' }, !m.anulado && el('button', { className: 'enlace', onclick: () => anular(m) }, 'Anular'))))

  $('cuenta').replaceChildren(
    el('header', {},
      el('div', {},
        el('h1', {}, `${c.numero} · ${c.nombre}`),
        el('p', { className: 'datos' }, [c.telefono, c.limite && `Límite ${C.colones(c.limite)}`, c.nota].filter(Boolean).join(' · ')),
        el('button', { className: 'enlace', onclick: () => formCliente(c) }, 'Editar cliente'),
        !movs.length && el('button', { className: 'enlace', onclick: () => borrarCliente(c) }, 'Borrar')),
      el('div', { className: 'grande ' + est }, el('span', {}, ETIQUETA[est]), el('strong', {}, C.colones(s)))),
    el('div', { className: 'botones' },
      accion('jugada', 'Anotar jugada', 'principal'),
      accion('premio', 'Premio'),
      accion('abono', 'Abono'),
      accion('pago', 'Pagarle'),
      el('button', {
        className: 'copiar',
        onclick: async () => {
          const r = await window.escritorio.copiar(C.resumen(c, movs))
          avisar(r.ok ? 'Resumen copiado. Pégalo en WhatsApp.' : 'No se pudo copiar.', !r.ok)
        }
      }, 'Copiar resumen')),
    filas.length
      ? el('table', {},
        el('thead', {}, el('tr', {},
          el('th', {}, 'Fecha'), el('th', {}, 'Movimiento'), el('th', { className: 'der' }, 'Monto'),
          el('th', { className: 'der' }, 'Saldo'), el('th', {}))),
        el('tbody', {}, filas))
      : el('p', { className: 'vacio' }, 'Sin movimientos. Empieza con "Anotar jugada".'))
}

function pintar () {
  pintarLista()
  pintarCuenta()
}

async function iniciar () {
  $('carpeta').addEventListener('click', () => window.escritorio.abrirCarpeta())
  const r = await window.escritorio.cargar()
  if (!r.ok) {
    $('buscar').disabled = $('nuevo').disabled = true
    $('cuenta').replaceChildren(el('div', { className: 'inicio' },
      el('h1', {}, 'No se pudieron abrir los datos'),
      el('p', {}, r.error),
      el('p', {}, 'Cierra el programa, copia el archivo más reciente de la carpeta "copias" junto a donde va datos.json y ponle ese nombre.'),
      el('button', { className: 'principal', onclick: () => window.escritorio.abrirCarpeta() }, 'Abrir carpeta de datos')))
    return
  }
  datos = r.valor
  $('buscar').addEventListener('input', pintarLista)
  $('nuevo').addEventListener('click', () => formCliente())
  pintar()
}

iniciar()
