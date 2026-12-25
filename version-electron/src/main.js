const { app, BrowserWindow, Menu, clipboard, ipcMain, shell } = require('electron')
const path = require('node:path')
const fs = require('node:fs')
const { crearAlmacen } = require('./almacen.js')

// En el .exe portable los datos van junto al programa; en desarrollo, en la carpeta del proyecto.
const base = process.env.CUENTAS_DIR || process.env.PORTABLE_EXECUTABLE_DIR ||
  (app.isPackaged ? app.getPath('userData') : app.getAppPath())
const carpeta = path.join(base, 'CuentasTiempos-datos')
const almacen = crearAlmacen(carpeta)
let ventana

async function responder (accion) {
  try { return { ok: true, valor: await accion() } } catch (e) { return { ok: false, error: e.message } }
}

function crearVentana () {
  ventana = new BrowserWindow({
    width: 1180,
    height: 760,
    minWidth: 860,
    minHeight: 560,
    title: 'Cuentas Tiempos',
    backgroundColor: '#f4f5f2',
    webPreferences: { preload: path.join(__dirname, 'preload.js') }
  })
  ventana.webContents.setWindowOpenHandler(() => ({ action: 'deny' }))
  ventana.webContents.on('will-navigate', e => e.preventDefault())
  ventana.loadFile(path.join(__dirname, 'index.html'))
}

// Dos ventanas abiertas podrían pisarse los datos.
if (!app.requestSingleInstanceLock()) app.quit()
else {
  app.on('second-instance', () => {
    if (ventana?.isMinimized()) ventana.restore()
    ventana?.focus()
  })
  app.whenReady().then(() => {
    if (process.platform !== 'darwin') Menu.setApplicationMenu(null)
    ipcMain.handle('cargar', () => responder(() => almacen.cargar()))
    ipcMain.handle('guardar', (_e, datos) => responder(() => almacen.guardar(datos)))
    ipcMain.handle('copiar', (_e, texto) => responder(async () => { await clipboard.writeText(String(texto)) }))
    ipcMain.handle('abrirCarpeta', async () => {
      fs.mkdirSync(carpeta, { recursive: true })
      await shell.openPath(carpeta)
    })
    crearVentana()
  })
  app.on('window-all-closed', () => app.quit())
}
