const { contextBridge, ipcRenderer } = require('electron')

contextBridge.exposeInMainWorld('escritorio', {
  cargar: () => ipcRenderer.invoke('cargar'),
  guardar: datos => ipcRenderer.invoke('guardar', datos),
  copiar: texto => ipcRenderer.invoke('copiar', texto),
  abrirCarpeta: () => ipcRenderer.invoke('abrirCarpeta')
})
