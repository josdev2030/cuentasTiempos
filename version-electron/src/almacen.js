const fs = require('node:fs')
const path = require('node:path')

const MAX_COPIAS = 30

function crearAlmacen (carpeta, ahora = () => new Date()) {
  const archivo = path.join(carpeta, 'datos.json')
  const copias = path.join(carpeta, 'copias')
  let cargado = false

  const listarCopias = () =>
    fs.existsSync(copias) ? fs.readdirSync(copias).filter(f => /^datos-.*\.json$/.test(f)).sort() : []

  function cargar () {
    if (!fs.existsSync(archivo)) {
      if (listarCopias().length) throw new Error('No se encuentra datos.json, pero sí hay copias de seguridad en la carpeta "copias".')
      cargado = true
      return { version: 1, clientes: [], movimientos: [] }
    }
    const texto = fs.readFileSync(archivo, 'utf8')
    let datos = null
    try { datos = JSON.parse(texto) } catch {}
    if (!Array.isArray(datos?.clientes) || !Array.isArray(datos?.movimientos)) {
      throw new Error('El archivo datos.json está dañado. No se ha modificado.')
    }
    cargado = true
    return datos
  }

  // Guarda cómo estaban los datos antes del primer cambio del día.
  function copiaDiaria () {
    if (!fs.existsSync(archivo)) return
    const d = ahora()
    const dia = [d.getFullYear(), String(d.getMonth() + 1).padStart(2, '0'), String(d.getDate()).padStart(2, '0')].join('-')
    const destino = path.join(copias, `datos-${dia}.json`)
    if (fs.existsSync(destino)) return
    fs.mkdirSync(copias, { recursive: true })
    fs.copyFileSync(archivo, destino)
    for (const vieja of listarCopias().slice(0, -MAX_COPIAS)) fs.rmSync(path.join(copias, vieja))
  }

  function guardar (datos) {
    if (!cargado) throw new Error('No se puede guardar: los datos no se cargaron bien.')
    fs.mkdirSync(carpeta, { recursive: true })
    copiaDiaria()
    // Escribir aparte y renombrar evita un archivo a medias si se va la luz.
    const temporal = archivo + '.tmp'
    const fd = fs.openSync(temporal, 'w')
    try {
      fs.writeFileSync(fd, JSON.stringify(datos, null, 1))
      fs.fsyncSync(fd)
    } finally { fs.closeSync(fd) }
    fs.renameSync(temporal, archivo)
  }

  return { cargar, guardar }
}

module.exports = { crearAlmacen }
