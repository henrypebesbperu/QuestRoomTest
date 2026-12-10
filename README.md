# QuestRoomTest

Proyecto mínimo (Unity 6000.5.0f1) para comprobar **solo** que Meta Quest 3 entrega la sala escaneada a una app de Unity con AR Foundation + OpenXR (sin Meta XR SDK).

## Uso
1. Abrir el proyecto con Unity 6000.5.0f1 (módulo Android instalado).
2. Conectar las gafas por USB (modo desarrollador, `adb devices` debe mostrar `device`).
3. Menú **RoomTest › Compilar, instalar y abrir en las gafas** (compila Development Build, instala y abre).
4. En las gafas aceptar el permiso de **datos espaciales**.

## Qué se ve
- Un texto delante con: permiso, estado de ARSession, passthrough, subsistemas y conteo de suelo / paredes / techo / muebles.
- Contornos: suelo verde, paredes azul, techo amarillo, otros blanco, muebles naranja.

Si no aparece nada: Ajustes › Entorno físico › Configuración del espacio, y volver a abrir la app.

## Log
```
adb logcat -s Unity | findstr ROOMTEST
```
