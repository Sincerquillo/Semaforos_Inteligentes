/*
  ==========================================================================
   Sistema de Semáforos Inteligentes — Grupo S.I.N.C.E.R. (UNPHU)
   Firmware de la intersección A (maqueta física) — Arduino Mega 2560
  --------------------------------------------------------------------------
   Versión: Fase 6B — coordinación A–B y motivo del fin del verde (2026-12-06)
            (Fase 1, paso 1B — lógica de control completa: 2026-11-28)

   QUÉ HACE
     - Al encender (o al pulsar RESET) prueba cada luz una por una para
       comprobar el cableado. Se puede desactivar con PRUEBA_DE_LUCES.
     - Lee los 12 sensores cada 50 ms con antirrebote: un sensor cambia de
       estado solo tras 3 lecturas iguales seguidas.
     - Always-Red: sin demanda, todos los semáforos quedan en rojo. Un acceso
       sin vehículos detectados nunca recibe verde. La única excepción es la
       emergencia (ver EMERGENCIA_REQUIERE_DEMANDA).
     - Fila de espera: un acceso con detección entra en la fila y los accesos
       se atienden en orden. N -> S -> E -> O solo resuelve empates. El acceso
       que acaba de tener verde debe volver a pedir paso y queda detrás de los
       que ya esperaban.
     - Verde: dura al menos VMIN, se extiende mientras haya detección y
       termina tras EXT sin detección o al llegar a VMAX.
     - Transición segura: verde -> amarillo -> despeje (todo en rojo) ->
       siguiente acceso. La función cambiarColor() es el candado de
       seguridad: se niega a dar dos verdes a la vez y a pasar de verde a
       rojo sin amarillo, venga de donde venga la orden.
     - Turno manual (M), emergencia (E), cancelación de la emergencia (C) y
       cambio de tiempos (T).
     - Coordinación A–B (Fase 6, comando X): la computadora puede pedir el
       corredor Este–Oeste (Este y Oeste en verde a la vez, solo los que
       tienen vehículos) o retener accesos (no reciben verde). Si deja de
       confirmarlo durante CONFIRMACION_COORDINACION_MS, se vuelve solo al
       modo normal.
     - En cada amarillo informa por qué terminó el verde (campo "fin").
     - Funciona aunque la computadora esté desconectada. La computadora
       supervisa y solicita, pero este programa tiene la última palabra sobre
       la seguridad.
     Dentro de loop() no se usa delay(): todo se controla con millis().

   DISTRIBUCIÓN DE PINES (cada vía: sus 3 luces y, justo después, sus 3 sensores)
       Vía     Rojo  Amarillo  Verde  |  S1   S2   S3
       Norte     4      5        6    |   7    8    9
       Sur      10     11       12    |  13   14   15
       Este     22     23       24    |  25   26   27
       Oeste    28     29       30    |  31   32   33
     S1 = cerca de la línea de pare, S2 = zona intermedia, S3 = zona lejana.

   NOTAS SOBRE LOS PINES
     - Pines 0 y 1: no se usan; son la comunicación USB con la computadora.
     - Pin 13 (S1 Sur): la placa tiene conectado ahí su LED "L". Este firmware
       NO usa LED_BUILTIN ni el pin 13 para otra cosa. El LED "L" se enciende
       y se apaga al ritmo de ese sensor, y parpadea al reiniciar la placa.
       Es normal.
     - Pines 14 y 15 (S2 y S3 Sur): son Serial3 del Mega. Este firmware NO usa
       Serial3, así que funcionan como entradas digitales normales.
     - Pines libres: 2, 3, 16 a 21, 34 a 53 y A0 a A15.

   PROTOCOLO SERIAL (115200 baudios; un mensaje por línea, terminado en \n)
     Comandos:
       ?               envía el estado en ese momento
       K               envía la configuración de tiempos
       M,<acceso>      turno manual para N, S, E u O
       E,<acceso>      emergencia para N, S, E u O
       C               cancela la emergencia
       T,<PARAM>,<ms>  cambia un tiempo: VMIN, VMAX, EXT, AMA, DES, MAN o EMG
       X,<c>,<r>       coordinación: c = 1 pide el corredor y 0 no; r son los
                       accesos retenidos ("-" = ninguno). Ejemplos: X,1,-  X,0,O
     Mensajes (JSON de una línea): inicio, estado, fase, luz, sensor, config y resp.
     Fases: REPOSO, VERDE, AMARILLO y DESPEJE.
     Turnos: NORMAL, MANUAL, EMERGENCIA y CORREDOR (Este y Oeste a la vez).
     "estado" termina con "corr" (corredor pedido) y "ret" (accesos retenidos).
     "fase" de un amarillo trae "fin": SIN_DEMANDA, MAXIMO, MANUAL, EMERGENCIA
     o COORDINACION.
     Reglas completas: docs/ESPECIFICACION.md, secciones 5.5 y 5.6.

   Guía de armado y pruebas: docs/guia-pines-y-cableado.md
  ==========================================================================
*/

// ==========================================================================
// 1. CONFIGURACIÓN (valores que se pueden cambiar)
// ==========================================================================

// true  = el sensor pone su salida en LOW cuando detecta (FC-51, TCRT5000).
//         Se usa INPUT_PULLUP, así un sensor desconectado se lee "sin vehículo".
// false = el sensor pone su salida en HIGH cuando detecta.
const bool SENSOR_ACTIVO_EN_BAJO = true;

// true = al arrancar, enciende cada luz sola durante PRUEBA_MS_POR_LUZ.
const bool PRUEBA_DE_LUCES = true;
const unsigned long PRUEBA_MS_POR_LUZ = 400;  

// Turno manual: true = se rechaza si el acceso no tiene vehículos detectados
// (respeta Always-Red). Decisión del equipo (F0-4 / PC-03).
const bool MANUAL_REQUIERE_DEMANDA = true;

// Emergencia: false = se atiende aunque el acceso no tenga vehículos
// detectados, porque la solicitud misma es la demanda. Decisión del equipo (F0-4).
const bool EMERGENCIA_REQUIERE_DEMANDA = false;

// Tiempo mínimo entre dos órdenes manuales aceptadas.
const unsigned long MINIMO_ENTRE_MANUALES_MS = 5000;

// Coordinación A–B (Fase 6): cada comando X vale este tiempo. Si la
// computadora deja de enviarlo (por ejemplo, se cerró la aplicación), el
// corredor y las retenciones terminan solos y vuelve el modo normal.
const unsigned long CONFIRMACION_COORDINACION_MS = 3000;

const unsigned long BAUDIOS = 115200;
const unsigned long INTERVALO_SENSORES_MS = 50;   // cada cuánto se leen los sensores
const uint8_t LECTURAS_ANTIRREBOTE = 3;           // lecturas iguales seguidas para aceptar un cambio
const unsigned long INTERVALO_ESTADO_MS = 1000;   // cada cuánto se envía el estado completo

// Tiempos del controlador, en milisegundos (especificación, sección 5.4).
// Se guardan en RAM: al reiniciarse, la placa vuelve a estos valores.
unsigned long tiempoVerdeMinimo = 6000;   // VMIN
unsigned long tiempoExtension   = 2000;   // EXT
unsigned long tiempoVerdeMaximo = 20000;  // VMAX
unsigned long tiempoAmarillo    = 3000;   // AMA
unsigned long tiempoDespeje     = 1000;   // DES
unsigned long tiempoManual      = 8000;   // MAN
unsigned long tiempoEmergencia  = 10000;  // EMG

// Tabla de los tiempos que se pueden cambiar con el comando T, con los
// límites que acepta (en milisegundos). Cada fila guarda el nombre del
// parámetro, la dirección (&) de la variable que cambia y sus límites.
// El amarillo nunca baja de 2 s (especificación, sección 5.4); los demás
// límites son una propuesta pendiente de confirmar (F0-9).
// Este orden es también el del mensaje "config".
struct ParametroTiempo {
  const char* nombre;
  unsigned long* valor;
  unsigned long minimo;
  unsigned long maximo;
};

ParametroTiempo PARAMETROS[] = {
  {"VMIN", &tiempoVerdeMinimo, 1000,  60000},
  {"VMAX", &tiempoVerdeMaximo, 1000, 120000},
  {"EXT",  &tiempoExtension,    500,  10000},
  {"AMA",  &tiempoAmarillo,    2000,  10000},
  {"DES",  &tiempoDespeje,      500,  10000},
  {"MAN",  &tiempoManual,      1000,  60000},
  {"EMG",  &tiempoEmergencia,  1000,  60000},
};
const uint8_t NUM_PARAMETROS = sizeof(PARAMETROS) / sizeof(PARAMETROS[0]);

// ==========================================================================
// 2. ACCESOS, COLORES Y PINES
// ==========================================================================

const uint8_t NUM_ACCESOS  = 4;   // 0 = Norte, 1 = Sur, 2 = Este, 3 = Oeste
const uint8_t NUM_COLORES  = 3;   // 0 = rojo, 1 = amarillo, 2 = verde
const uint8_t NUM_SENSORES = 3;   // 0 = S1, 1 = S2, 2 = S3

const char LETRA_ACCESO[NUM_ACCESOS] = {'N', 'S', 'E', 'O'};
const uint8_t ESTE  = 2;   // los dos accesos del corredor Este–Oeste
const uint8_t OESTE = 3;

const uint8_t ROJO     = 0;
const uint8_t AMARILLO = 1;
const uint8_t VERDE    = 2;
const char LETRA_COLOR[NUM_COLORES] = {'R', 'A', 'V'};   // como en el campo "luces"

// PIN_LUZ[acceso][color]
const uint8_t PIN_LUZ[NUM_ACCESOS][NUM_COLORES] = {
  // rojo  amarillo  verde
  {   4,      5,       6 },   // Norte
  {  10,     11,      12 },   // Sur
  {  22,     23,      24 },   // Este
  {  28,     29,      30 },   // Oeste
};

// PIN_SENSOR[acceso][sensor]
const uint8_t PIN_SENSOR[NUM_ACCESOS][NUM_SENSORES] = {
  //  S1   S2   S3
  {    7,   8,   9 },   // Norte
  {   13,  14,  15 },   // Sur   (13 = LED "L" de la placa; 14 y 15 = Serial3, sin usar)
  {   25,  26,  27 },   // Este
  {   31,  32,  33 },   // Oeste
};

// ==========================================================================
// 3. FASES Y TURNOS
// ==========================================================================

// REPOSO   = todo en rojo y nadie esperando.
// VERDE    = el acceso activo tiene verde.
// AMARILLO = el acceso activo tiene amarillo.
// DESPEJE  = todo en rojo durante DES antes del siguiente verde.
enum Fase : uint8_t { FASE_REPOSO, FASE_VERDE, FASE_AMARILLO, FASE_DESPEJE };
const char* const NOMBRE_FASE[] = {"REPOSO", "VERDE", "AMARILLO", "DESPEJE"};

// CORREDOR = Este y Oeste en verde a la vez (coordinación A–B, Fase 6).
enum Turno : uint8_t { TURNO_NORMAL, TURNO_MANUAL, TURNO_EMERGENCIA, TURNO_CORREDOR };
const char* const NOMBRE_TURNO[] = {"NORMAL", "MANUAL", "EMERGENCIA", "CORREDOR"};

// Por qué terminó un verde: va en el mensaje "fase" de cada amarillo (campo "fin").
enum MotivoFin : uint8_t { FIN_NINGUNO, FIN_SIN_DEMANDA, FIN_MAXIMO, FIN_MANUAL, FIN_EMERGENCIA, FIN_COORDINACION };
const char* const NOMBRE_FIN[] = {"-", "SIN_DEMANDA", "MAXIMO", "MANUAL", "EMERGENCIA", "COORDINACION"};

const int8_t NINGUNO = -1;   // "ningún acceso"; en los mensajes se escribe "-"

// ==========================================================================
// 4. ESTADO EN MEMORIA
// ==========================================================================

uint8_t colorActual[NUM_ACCESOS];                      // color que muestra cada semáforo
bool sensorDetecta[NUM_ACCESOS][NUM_SENSORES];         // estado aceptado de cada sensor
uint8_t lecturasDistintas[NUM_ACCESOS][NUM_SENSORES];  // lecturas seguidas distintas a ese estado

uint8_t fila[NUM_ACCESOS];   // accesos que esperan turno, en orden de llegada
uint8_t largoFila = 0;

Fase faseActual = FASE_DESPEJE;
Turno turnoActual = TURNO_NORMAL;
int8_t accesoActivo = NINGUNO;      // acceso en verde o amarillo (NINGUNO en despeje y reposo)
unsigned long inicioFaseMs = 0;     // millis() cuando empezó la fase (o el turno) actual
unsigned long ultimaDeteccionMs = 0;  // última vez que el acceso en verde tuvo detección

int8_t manualAcceso = NINGUNO;      // acceso con turno manual pendiente o en verde
int8_t emergenciaAcceso = NINGUNO;  // acceso con emergencia pendiente o en verde
unsigned long ultimaOrdenManualMs = 0;
bool huboOrdenManual = false;

// Coordinación A–B (Fase 6): lo que pidió la computadora con el último comando X.
bool corredorPedido = false;
bool retenido[NUM_ACCESOS] = {false, false, false, false};
unsigned long ultimaCoordinacionMs = 0;

unsigned long ultimaLecturaSensoresMs = 0;
unsigned long ultimoEstadoMs = 0;

const uint8_t LARGO_MAXIMO_COMANDO = 24;
char comando[LARGO_MAXIMO_COMANDO + 1];   // comando que se está recibiendo
uint8_t largoComando = 0;
bool comandoDemasiadoLargo = false;

// ==========================================================================
// 5. ARRANQUE
// ==========================================================================

void setup() {
  Serial.begin(BAUDIOS);

  // Luces: salidas, todas apagadas.
  for (uint8_t a = 0; a < NUM_ACCESOS; a++) {
    for (uint8_t c = 0; c < NUM_COLORES; c++) {
      pinMode(PIN_LUZ[a][c], OUTPUT);
      digitalWrite(PIN_LUZ[a][c], LOW);
    }
  }

  // Sensores: entradas. Con INPUT_PULLUP, un pin sin nada conectado se lee
  // HIGH, que para un sensor activo en bajo significa "sin vehículo".
  for (uint8_t a = 0; a < NUM_ACCESOS; a++) {
    for (uint8_t s = 0; s < NUM_SENSORES; s++) {
      pinMode(PIN_SENSOR[a][s], SENSOR_ACTIVO_EN_BAJO ? INPUT_PULLUP : INPUT);
    }
  }

  if (PRUEBA_DE_LUCES) {
    pruebaDeLuces();
  }

  // Always-Red: todos los semáforos en rojo.
  for (uint8_t a = 0; a < NUM_ACCESOS; a++) {
    ponerColor(a, ROJO);
  }

  // Estado inicial de los sensores: una lectura directa.
  for (uint8_t a = 0; a < NUM_ACCESOS; a++) {
    for (uint8_t s = 0; s < NUM_SENSORES; s++) {
      sensorDetecta[a][s] = leerSensor(a, s);
      lecturasDistintas[a][s] = 0;
    }
  }

  // Se descarta lo que llegó durante el arranque: la computadora debe esperar
  // el mensaje "inicio" antes de enviar comandos.
  while (Serial.available() > 0) {
    Serial.read();
  }

  // El controlador empieza con un despeje: todo en rojo durante DES antes del
  // primer verde (la prueba de luces acaba de encender el verde del Oeste).
  unsigned long ahora = millis();
  faseActual = FASE_DESPEJE;
  accesoActivo = NINGUNO;
  turnoActual = TURNO_NORMAL;
  inicioFaseMs = ahora;
  ultimaLecturaSensoresMs = ahora;
  ultimoEstadoMs = ahora;

  Serial.print(F("{\"tipo\":\"inicio\",\"msg\":\"Semaforo listo\"}"));
  finDeMensaje();
  enviarEstado();
}

// ==========================================================================
// 6. CICLO PRINCIPAL
//    Sin delay(): cada tarea mira con millis() si ya le toca y, si no, sigue.
// ==========================================================================

void loop() {
  atenderComandos();

  unsigned long ahora = millis();

  if (ahora - ultimaLecturaSensoresMs >= INTERVALO_SENSORES_MS) {
    ultimaLecturaSensoresMs = ahora;
    actualizarSensores();
  }

  vencerCoordinacion();
  actualizarFila();
  actualizarControl();

  if (ahora - ultimoEstadoMs >= INTERVALO_ESTADO_MS) {
    ultimoEstadoMs = ahora;
    enviarEstado();
  }
}

// ==========================================================================
// 7. LUCES
// ==========================================================================

// Enciende cada luz sola, una por una: Norte rojo, Norte amarillo, Norte verde,
// Sur rojo... hasta Oeste verde. Solo se ejecuta una vez, desde setup(); por
// eso aquí sí se usa delay().
void pruebaDeLuces() {
  for (uint8_t a = 0; a < NUM_ACCESOS; a++) {
    for (uint8_t c = 0; c < NUM_COLORES; c++) {
      digitalWrite(PIN_LUZ[a][c], HIGH);
      delay(PRUEBA_MS_POR_LUZ);
      digitalWrite(PIN_LUZ[a][c], LOW);
    }
  }
}

// Deja encendido solo el color indicado en el semáforo de un acceso.
// Primero apaga los otros dos colores y después enciende el pedido, para que
// un semáforo nunca muestre dos colores a la vez. No revisa reglas: durante
// la operación hay que usar cambiarColor().
void ponerColor(uint8_t acceso, uint8_t color) {
  for (uint8_t c = 0; c < NUM_COLORES; c++) {
    if (c != color) {
      digitalWrite(PIN_LUZ[acceso][c], LOW);
    }
  }
  digitalWrite(PIN_LUZ[acceso][color], HIGH);
  colorActual[acceso] = color;
}

// CANDADO DE SEGURIDAD. Es la única forma de cambiar un color durante la
// operación. Si el cambio es inseguro, no lo hace y devuelve false:
//   - verde: solo si este acceso y TODOS los demás están en rojo (única
//     excepción: Este y Oeste juntos en el corredor, ver puedeDarVerde);
//   - amarillo: solo después de verde;
//   - rojo: nunca directo desde verde (siempre pasa por amarillo).
// Si el cambio se hace, lo avisa con un mensaje "luz".
bool cambiarColor(uint8_t acceso, uint8_t color) {
  uint8_t anterior = colorActual[acceso];
  if (anterior == color) {
    return true;
  }

  if (color == VERDE) {
    if (!puedeDarVerde(acceso)) {
      return false;
    }
  } else if (color == AMARILLO) {
    if (anterior != VERDE) {
      return false;
    }
  } else if (anterior == VERDE) {   // rojo
    return false;
  }

  ponerColor(acceso, color);
  enviarLuz(acceso, anterior, color);
  return true;
}

bool esDelCorredor(uint8_t acceso) {
  return acceso == ESTE || acceso == OESTE;
}

// Un acceso recibe verde solo desde rojo y con todos los demás en rojo.
// Única excepción (Fase 6, PC-01): durante el verde del corredor, Este puede
// ponerse en verde con Oeste en verde (y al revés), siempre con Norte y Sur
// en rojo. Solo siguen recto.
bool puedeDarVerde(uint8_t acceso) {
  if (colorActual[acceso] != ROJO) {
    return false;
  }
  bool enCorredor = faseActual == FASE_VERDE && turnoActual == TURNO_CORREDOR && esDelCorredor(acceso);
  for (uint8_t a = 0; a < NUM_ACCESOS; a++) {
    if (a == acceso || colorActual[a] == ROJO) {
      continue;
    }
    bool socioEnVerde = enCorredor && esDelCorredor(a) && colorActual[a] == VERDE;
    if (!socioEnVerde) {
      return false;
    }
  }
  return true;
}

// ==========================================================================
// 8. SENSORES
// ==========================================================================

// Devuelve true si el sensor ve un vehículo (lectura directa, sin antirrebote).
bool leerSensor(uint8_t acceso, uint8_t sensor) {
  int nivel = digitalRead(PIN_SENSOR[acceso][sensor]);
  if (SENSOR_ACTIVO_EN_BAJO) {
    return nivel == LOW;
  }
  return nivel == HIGH;
}

// Antirrebote: un sensor cambia de estado solo después de LECTURAS_ANTIRREBOTE
// lecturas seguidas distintas al estado aceptado. Cada cambio se informa.
void actualizarSensores() {
  for (uint8_t a = 0; a < NUM_ACCESOS; a++) {
    for (uint8_t s = 0; s < NUM_SENSORES; s++) {
      bool lectura = leerSensor(a, s);
      if (lectura == sensorDetecta[a][s]) {
        lecturasDistintas[a][s] = 0;
      } else {
        lecturasDistintas[a][s]++;
        if (lecturasDistintas[a][s] >= LECTURAS_ANTIRREBOTE) {
          sensorDetecta[a][s] = lectura;
          lecturasDistintas[a][s] = 0;
          enviarCambioSensor(a, s);
        }
      }
    }
  }
}

// Ocupación aproximada de un acceso: cuántos de sus 3 sensores detectan (0 a 3).
// No es una cuenta de vehículos.
uint8_t ocupacion(uint8_t acceso) {
  uint8_t total = 0;
  for (uint8_t s = 0; s < NUM_SENSORES; s++) {
    if (sensorDetecta[acceso][s]) {
      total++;
    }
  }
  return total;
}

// Un acceso tiene demanda si al menos uno de sus sensores detecta un vehículo.
bool tieneDemanda(uint8_t acceso) {
  return ocupacion(acceso) > 0;
}

// ==========================================================================
// 9. FILA DE ESPERA
// ==========================================================================

bool estaEnFila(uint8_t acceso) {
  for (uint8_t i = 0; i < largoFila; i++) {
    if (fila[i] == acceso) {
      return true;
    }
  }
  return false;
}

// Agrega el acceso al final de la fila, si no estaba.
void agregarAFila(uint8_t acceso) {
  if (!estaEnFila(acceso) && largoFila < NUM_ACCESOS) {
    fila[largoFila] = acceso;
    largoFila++;
  }
}

// Saca el acceso de la fila (si estaba) y corre los demás un lugar.
void quitarDeFila(uint8_t acceso) {
  for (uint8_t i = 0; i < largoFila; i++) {
    if (fila[i] == acceso) {
      for (uint8_t j = i; j + 1 < largoFila; j++) {
        fila[j] = fila[j + 1];
      }
      largoFila--;
      return;
    }
  }
}

// Mantiene la fila al día con lo que ven los sensores:
//   - un acceso con detección entra al final de la fila, salvo que sea el
//     que tiene el verde ahora;
//   - un acceso que se queda sin detección sale de la fila.
// El acceso que acaba de tener verde vuelve a entrar (al final) durante su
// amarillo si sigue detectando: así "vuelve a pedir paso" y no se adelanta.
// Se recorren en orden N, S, E, O: si varios empiezan a pedir paso en la
// misma lectura, ese orden resuelve el empate.
void actualizarFila() {
  for (uint8_t a = 0; a < NUM_ACCESOS; a++) {
    // En el corredor tienen el verde Este y Oeste, aunque accesoActivo sea NINGUNO.
    bool tieneElVerde = (faseActual == FASE_VERDE &&
                         (accesoActivo == a || (turnoActual == TURNO_CORREDOR && colorActual[a] == VERDE)));
    if (!tieneDemanda(a)) {
      quitarDeFila(a);
    } else if (!tieneElVerde) {
      agregarAFila(a);
    }
  }
}

// ==========================================================================
// 10. LÓGICA DE CONTROL
// ==========================================================================

void actualizarControl() {
  unsigned long ahora = millis();
  unsigned long transcurrido = ahora - inicioFaseMs;

  switch (faseActual) {
    case FASE_VERDE:
      if (turnoActual == TURNO_CORREDOR) {
        atenderCorredor(ahora, transcurrido);
      } else {
        atenderVerde(ahora, transcurrido);
      }
      break;
    case FASE_AMARILLO:
      if (transcurrido >= tiempoAmarillo) {
        iniciarDespeje();
      }
      break;
    case FASE_DESPEJE:
      if (transcurrido >= tiempoDespeje) {
        elegirSiguiente();
      }
      break;
    case FASE_REPOSO:
      elegirSiguiente();
      break;
  }
}

void atenderVerde(unsigned long ahora, unsigned long transcurrido) {
  if (tieneDemanda(accesoActivo)) {
    ultimaDeteccionMs = ahora;
  }

  // Si llega una emergencia o un turno manual para el mismo acceso que ya
  // tiene verde, el verde sigue (sin pasar por rojo) pero se convierte en
  // ese turno, que empieza a contar desde ahora.
  if (emergenciaAcceso == accesoActivo && turnoActual != TURNO_EMERGENCIA) {
    if (turnoActual == TURNO_MANUAL) {
      manualAcceso = NINGUNO;   // la emergencia reemplaza al turno manual
    }
    cambiarFase(FASE_VERDE, accesoActivo, TURNO_EMERGENCIA, FIN_NINGUNO);
    return;
  }
  if (manualAcceso == accesoActivo && turnoActual == TURNO_NORMAL) {
    cambiarFase(FASE_VERDE, accesoActivo, TURNO_MANUAL, FIN_NINGUNO);
    return;
  }
  // Fase 6: con el corredor pedido, un verde normal de Este u Oeste pasa a
  // ser el del corredor sin cortarse, y el otro acceso se suma si tiene vehículos.
  if (corredorPedido && turnoActual == TURNO_NORMAL && esDelCorredor((uint8_t)accesoActivo) &&
      emergenciaAcceso == NINGUNO) {
    cambiarFase(FASE_VERDE, NINGUNO, TURNO_CORREDOR, FIN_NINGUNO);
    ultimaDeteccionMs = ahora;
    unirAlCorredor();
    return;
  }

  MotivoFin motivo = motivoParaTerminar(ahora, transcurrido);
  if (motivo != FIN_NINGUNO) {
    iniciarAmarillo(motivo);
  }
}

// Decide si el verde del acceso activo debe terminar ahora y por qué.
// Devuelve FIN_NINGUNO si todavía no termina.
MotivoFin motivoParaTerminar(unsigned long ahora, unsigned long transcurrido) {
  // 1. Emergencia para otro acceso: el verde termina ya, sin esperar el
  //    verde mínimo (pero siempre pasa por amarillo y despeje).
  if (emergenciaAcceso != NINGUNO && emergenciaAcceso != accesoActivo) {
    return FIN_EMERGENCIA;
  }

  // 2. Turnos de duración fija.
  if (turnoActual == TURNO_EMERGENCIA) {
    return transcurrido >= tiempoEmergencia ? FIN_EMERGENCIA : FIN_NINGUNO;
  }
  if (turnoActual == TURNO_MANUAL) {
    return transcurrido >= tiempoManual ? FIN_MANUAL : FIN_NINGUNO;
  }

  // 3. Turno normal.
  //    Un turno manual pedido para otro acceso solo espera el verde mínimo.
  if (manualAcceso != NINGUNO) {
    return transcurrido >= tiempoVerdeMinimo ? FIN_MANUAL : FIN_NINGUNO;
  }
  //    El corredor (Fase 6) tiene prioridad sobre el verde de Norte o Sur:
  //    termina al cumplir el mínimo, si Este u Oeste tienen vehículos.
  if (corredorPedido && turnoActual == TURNO_NORMAL && (tieneDemanda(ESTE) || tieneDemanda(OESTE))) {
    return transcurrido >= tiempoVerdeMinimo ? FIN_COORDINACION : FIN_NINGUNO;
  }
  //    Si no, termina al llegar al máximo, o tras el mínimo si pasan EXT ms
  //    sin detección.
  if (transcurrido >= tiempoVerdeMaximo) {
    return FIN_MAXIMO;
  }
  if (transcurrido >= tiempoVerdeMinimo && (ahora - ultimaDeteccionMs) >= tiempoExtension) {
    return FIN_SIN_DEMANDA;
  }
  return FIN_NINGUNO;
}

// Al terminar el despeje (o en reposo) decide quién recibe el verde.
// Prioridad: emergencia, corredor, turno manual y primer acceso de la fila
// que no esté retenido. Si no hay nadie, todo queda en rojo (reposo).
void elegirSiguiente() {
  if (emergenciaAcceso != NINGUNO) {
    if (EMERGENCIA_REQUIERE_DEMANDA && !tieneDemanda(emergenciaAcceso)) {
      emergenciaAcceso = NINGUNO;   // sin vehículos: no recibe verde
    } else {
      iniciarVerde(emergenciaAcceso, TURNO_EMERGENCIA);
      return;
    }
  }

  // Fase 6: el corredor va antes que los turnos manuales y que la fila.
  if (corredorPedido && (tieneDemanda(ESTE) || tieneDemanda(OESTE))) {
    iniciarCorredor();
    return;
  }

  if (manualAcceso != NINGUNO) {
    if (MANUAL_REQUIERE_DEMANDA && !tieneDemanda(manualAcceso)) {
      manualAcceso = NINGUNO;   // el acceso se quedó sin vehículos: se descarta
    } else {
      iniciarVerde(manualAcceso, TURNO_MANUAL);
      return;
    }
  }

  // Primer acceso de la fila que no esté retenido (Fase 6). El retenido
  // conserva su lugar: cuando se libera, es el siguiente si nadie esperaba antes.
  for (uint8_t i = 0; i < largoFila; i++) {
    if (!retenido[fila[i]]) {
      iniciarVerde(fila[i], TURNO_NORMAL);
      return;
    }
  }

  if (faseActual != FASE_REPOSO) {
    cambiarFase(FASE_REPOSO, NINGUNO, TURNO_NORMAL, FIN_NINGUNO);
  }
}

// Da el verde a un acceso. Solo se llama cuando todo está en rojo: al
// terminar el despeje o en reposo.
void iniciarVerde(uint8_t acceso, Turno turno) {
  // Always-Red: un turno normal nunca da verde a un acceso sin demanda.
  if (turno == TURNO_NORMAL && !tieneDemanda(acceso)) {
    return;
  }
  if (!cambiarColor(acceso, VERDE)) {
    return;   // el candado de seguridad no lo permitió
  }
  quitarDeFila(acceso);
  ultimaDeteccionMs = millis();
  cambiarFase(FASE_VERDE, acceso, turno, FIN_NINGUNO);
}

// Termina el verde del acceso activo: pasa a amarillo. "motivo" dice por qué
// (va en el mensaje "fase").
void iniciarAmarillo(MotivoFin motivo) {
  if (!cambiarColor(accesoActivo, AMARILLO)) {
    return;
  }
  if (turnoActual == TURNO_MANUAL) {
    manualAcceso = NINGUNO;       // el turno manual terminó
  } else if (turnoActual == TURNO_EMERGENCIA) {
    emergenciaAcceso = NINGUNO;   // la emergencia terminó
  }
  cambiarFase(FASE_AMARILLO, accesoActivo, turnoActual, motivo);
}

// Termina el amarillo: todo en rojo durante DES.
void iniciarDespeje() {
  if (turnoActual == TURNO_CORREDOR) {
    // Fin del corredor: Este y Oeste pasan de amarillo a rojo juntos.
    for (uint8_t a = ESTE; a <= OESTE; a++) {
      if (colorActual[a] == AMARILLO) {
        cambiarColor(a, ROJO);
      }
    }
  } else if (!cambiarColor(accesoActivo, ROJO)) {
    return;
  }
  cambiarFase(FASE_DESPEJE, NINGUNO, TURNO_NORMAL, FIN_NINGUNO);
}

// Cambia la fase (o el turno) y lo avisa con un mensaje "fase". "fin" solo
// se usa al pasar a amarillo (por qué terminó el verde); en los demás casos
// va FIN_NINGUNO. No tiene valor por defecto a propósito: el Arduino IDE no
// genera la declaración automática de las funciones con valores por defecto.
void cambiarFase(Fase fase, int8_t acceso, Turno turno, MotivoFin fin) {
  faseActual = fase;
  accesoActivo = acceso;
  turnoActual = turno;
  inicioFaseMs = millis();
  enviarFase(fin);
}

// ==========================================================================
// 10b. CORREDOR ESTE–OESTE Y RETENCIONES (coordinación A–B, Fase 6)
//      La computadora decide cuándo pedirlos (comando X). Este programa solo
//      los aplica, siempre con el candado de seguridad.
// ==========================================================================

// Desde todo en rojo (fin del despeje o reposo): empieza el verde del corredor.
void iniciarCorredor() {
  cambiarFase(FASE_VERDE, NINGUNO, TURNO_CORREDOR, FIN_NINGUNO);
  ultimaDeteccionMs = millis();
  unirAlCorredor();
}

// Verde del corredor: Este y Oeste a la vez, pero solo los que tienen
// vehículos (Always-Red). Uno que está en rojo recibe verde apenas detecta un
// vehículo. Termina con amarillo y despeje: enseguida si llega una emergencia,
// y después del verde mínimo si la computadora ya no pide el corredor o si
// Este y Oeste pasan EXT sin detección. El máximo de 35 s lo decide la
// computadora, que deja de pedirlo.
void atenderCorredor(unsigned long ahora, unsigned long transcurrido) {
  if (tieneDemanda(ESTE) || tieneDemanda(OESTE)) {
    ultimaDeteccionMs = ahora;
  }

  if (emergenciaAcceso != NINGUNO) {
    iniciarAmarilloCorredor(FIN_EMERGENCIA);
    return;
  }
  if (corredorPedido) {
    unirAlCorredor();
  }

  bool sinDeteccion = (ahora - ultimaDeteccionMs) >= tiempoExtension;
  if (transcurrido >= tiempoVerdeMinimo && (!corredorPedido || sinDeteccion)) {
    iniciarAmarilloCorredor(!corredorPedido ? FIN_COORDINACION : FIN_SIN_DEMANDA);
  }
}

// Este u Oeste en rojo y con vehículos se suman al verde del corredor.
void unirAlCorredor() {
  for (uint8_t a = ESTE; a <= OESTE; a++) {
    if (colorActual[a] == ROJO && tieneDemanda(a) && cambiarColor(a, VERDE)) {
      quitarDeFila(a);
    }
  }
}

// Fin del verde del corredor: los que estaban en verde pasan a amarillo juntos.
void iniciarAmarilloCorredor(MotivoFin motivo) {
  for (uint8_t a = ESTE; a <= OESTE; a++) {
    if (colorActual[a] == VERDE) {
      cambiarColor(a, AMARILLO);
    }
  }
  cambiarFase(FASE_AMARILLO, NINGUNO, TURNO_CORREDOR, motivo);
}

// Si la computadora dejó de confirmar la coordinación, vuelve el modo normal.
void vencerCoordinacion() {
  bool hayRetenidos = false;
  for (uint8_t a = 0; a < NUM_ACCESOS; a++) {
    if (retenido[a]) {
      hayRetenidos = true;
    }
  }
  if ((corredorPedido || hayRetenidos) &&
      millis() - ultimaCoordinacionMs >= CONFIRMACION_COORDINACION_MS) {
    corredorPedido = false;
    for (uint8_t a = 0; a < NUM_ACCESOS; a++) {
      retenido[a] = false;
    }
  }
}

// ==========================================================================
// 11. COMANDOS QUE LLEGAN POR USB
//     Cada comando se valida aquí, pero las luces solo cambian a través de
//     la lógica de control y del candado de seguridad.
// ==========================================================================

// Junta los caracteres que llegan hasta el salto de línea y entonces procesa
// el comando. No espera: si la línea todavía no está completa, sigue el ciclo.
void atenderComandos() {
  while (Serial.available() > 0) {
    char c = (char)Serial.read();

    if (c == '\n') {
      comando[largoComando] = '\0';
      if (comandoDemasiadoLargo) {
        enviarRespuesta(comando, false, "Comando demasiado largo");
      } else if (largoComando > 0) {
        procesarComando();
      }
      largoComando = 0;
      comandoDemasiadoLargo = false;
    } else if (c == '\r' || c == ' ' || c == '\t') {
      // Se ignoran: el Monitor Serie puede agregar \r y los espacios no importan.
    } else if (largoComando < LARGO_MAXIMO_COMANDO) {
      if (c < 32 || c > 126) {
        c = '#';   // carácter raro (por ejemplo, ruido): el comando no será válido
      }
      comando[largoComando++] = (char)toupper((unsigned char)c);   // acepta minúsculas
    } else {
      comandoDemasiadoLargo = true;
    }
  }
}

void procesarComando() {
  if (strcmp(comando, "?") == 0) {
    enviarEstado();
  } else if (strcmp(comando, "K") == 0) {
    enviarConfiguracion();
  } else if (strcmp(comando, "C") == 0) {
    comandoCancelar();
  } else if (comando[0] == 'M' && comando[1] == ',') {
    comandoManual();
  } else if (comando[0] == 'E' && comando[1] == ',') {
    comandoEmergencia();
  } else if (comando[0] == 'T' && comando[1] == ',') {
    comandoTiempo();
  } else if (comando[0] == 'X' && comando[1] == ',') {
    comandoCoordinacion();
  } else {
    enviarRespuesta(comando, false, "Comando desconocido");
  }
}

// Para "M,<acceso>" y "E,<acceso>": devuelve el acceso (0 a 3), o NINGUNO si
// el comando no tiene exactamente ese formato.
int8_t accesoDelComando() {
  if (strlen(comando) != 3) {
    return NINGUNO;
  }
  for (uint8_t a = 0; a < NUM_ACCESOS; a++) {
    if (comando[2] == LETRA_ACCESO[a]) {
      return a;
    }
  }
  return NINGUNO;
}

// M,<acceso> — turno manual. Se acepta solo si no hay una emergencia, el
// corredor ni otro turno manual en curso, si pasaron MINIMO_ENTRE_MANUALES_MS
// desde la última orden manual aceptada, si el acceso no está retenido por la
// coordinación y, si MANUAL_REQUIERE_DEMANDA, si el acceso tiene vehículos.
// La lógica de control respeta el verde mínimo del acceso actual y pasa por
// amarillo y despeje antes de dar el verde (durante MAN).
void comandoManual() {
  int8_t acceso = accesoDelComando();
  unsigned long ahora = millis();
  char texto[48];

  if (acceso == NINGUNO) {
    enviarRespuesta(comando, false, "Formato: M,<N|S|E|O>");
  } else if (emergenciaAcceso != NINGUNO) {
    enviarRespuesta(comando, false, "Hay una emergencia en curso");
  } else if (corredorPedido || turnoActual == TURNO_CORREDOR) {
    enviarRespuesta(comando, false, "Corredor Este-Oeste activo");
  } else if (manualAcceso != NINGUNO) {
    enviarRespuesta(comando, false, "Ya hay un turno manual en curso");
  } else if (huboOrdenManual && ahora - ultimaOrdenManualMs < MINIMO_ENTRE_MANUALES_MS) {
    snprintf(texto, sizeof(texto), "Espere %lu s entre ordenes manuales",
             MINIMO_ENTRE_MANUALES_MS / 1000);
    enviarRespuesta(comando, false, texto);
  } else if (retenido[acceso]) {
    snprintf(texto, sizeof(texto), "Acceso %c retenido por coordinacion", LETRA_ACCESO[acceso]);
    enviarRespuesta(comando, false, texto);
  } else if (MANUAL_REQUIERE_DEMANDA && !tieneDemanda(acceso)) {
    snprintf(texto, sizeof(texto), "Sin vehiculos detectados en %c", LETRA_ACCESO[acceso]);
    enviarRespuesta(comando, false, texto);
  } else {
    manualAcceso = acceso;
    ultimaOrdenManualMs = ahora;
    huboOrdenManual = true;
    enviarRespuesta(comando, true, "Turno manual aceptado");
  }
}

// E,<acceso> — emergencia. El verde actual pasa enseguida a amarillo y
// despeje, y luego el acceso pedido recibe verde durante EMG. Si el acceso
// pedido ya tiene verde, ese verde se convierte en el de emergencia. Solo
// se atiende una emergencia a la vez. Un turno manual que todavía esperaba
// se descarta, porque la emergencia tiene prioridad.
void comandoEmergencia() {
  int8_t acceso = accesoDelComando();
  char texto[48];

  if (acceso == NINGUNO) {
    enviarRespuesta(comando, false, "Formato: E,<N|S|E|O>");
  } else if (emergenciaAcceso == acceso) {
    enviarRespuesta(comando, true, "La emergencia ya estaba en curso");
  } else if (emergenciaAcceso != NINGUNO) {
    snprintf(texto, sizeof(texto), "Ya hay una emergencia en curso en %c",
             LETRA_ACCESO[emergenciaAcceso]);
    enviarRespuesta(comando, false, texto);
  } else if (EMERGENCIA_REQUIERE_DEMANDA && !tieneDemanda(acceso)) {
    snprintf(texto, sizeof(texto), "Sin vehiculos detectados en %c", LETRA_ACCESO[acceso]);
    enviarRespuesta(comando, false, texto);
  } else {
    emergenciaAcceso = acceso;
    bool manualEnVerde = (faseActual == FASE_VERDE && turnoActual == TURNO_MANUAL);
    if (!manualEnVerde) {
      manualAcceso = NINGUNO;   // descarta un turno manual que todavía esperaba
    }
    enviarRespuesta(comando, true, "Emergencia aceptada");
  }
}

// C — cancela la emergencia. Si todavía no tenía verde, se descarta; si ya lo
// tenía, ese verde termina ahora (con amarillo y despeje).
void comandoCancelar() {
  if (emergenciaAcceso == NINGUNO) {
    enviarRespuesta(comando, false, "No hay emergencia en curso");
    return;
  }
  enviarRespuesta(comando, true, "Emergencia cancelada");
  if (faseActual == FASE_VERDE && turnoActual == TURNO_EMERGENCIA) {
    iniciarAmarillo(FIN_EMERGENCIA);   // también borra la emergencia
  } else {
    emergenciaAcceso = NINGUNO;
  }
}

// T,<PARAM>,<ms> — cambia un tiempo, por ejemplo "T,VMIN,6000". El valor debe
// estar dentro de los límites de la tabla PARAMETROS, y VMIN no puede quedar
// mayor que VMAX. El cambio vale desde ese momento hasta el próximo reinicio.
void comandoTiempo() {
  const char* nombre = comando + 2;
  const char* coma = strchr(nombre, ',');
  if (coma == NULL || coma == nombre || coma[1] == '\0' || strlen(coma + 1) > 6) {
    enviarRespuesta(comando, false, "Formato: T,<PARAM>,<ms>");
    return;
  }
  for (const char* p = coma + 1; *p != '\0'; p++) {
    if (!isdigit((unsigned char)*p)) {
      enviarRespuesta(comando, false, "Formato: T,<PARAM>,<ms>");
      return;
    }
  }
  unsigned long valor = strtoul(coma + 1, NULL, 10);
  size_t largoNombre = coma - nombre;

  for (uint8_t i = 0; i < NUM_PARAMETROS; i++) {
    ParametroTiempo& parametro = PARAMETROS[i];
    if (strlen(parametro.nombre) != largoNombre ||
        strncmp(nombre, parametro.nombre, largoNombre) != 0) {
      continue;
    }

    char texto[48];
    if (valor < parametro.minimo || valor > parametro.maximo) {
      snprintf(texto, sizeof(texto), "Fuera de rango: %lu a %lu ms",
               parametro.minimo, parametro.maximo);
      enviarRespuesta(comando, false, texto);
    } else if (parametro.valor == &tiempoVerdeMinimo && valor > tiempoVerdeMaximo) {
      enviarRespuesta(comando, false, "VMIN no puede ser mayor que VMAX");
    } else if (parametro.valor == &tiempoVerdeMaximo && valor < tiempoVerdeMinimo) {
      enviarRespuesta(comando, false, "VMAX no puede ser menor que VMIN");
    } else {
      *parametro.valor = valor;
      snprintf(texto, sizeof(texto), "%s = %lu ms", parametro.nombre, valor);
      enviarRespuesta(comando, true, texto);
    }
    return;
  }

  enviarRespuesta(comando, false, "Parametro desconocido");
}

// X,<c>,<r> — coordinación A–B (Fase 6). c = 1 pide el corredor Este–Oeste y
// c = 0 no; r son los accesos retenidos, por ejemplo "O", o "-" si no hay
// ninguno. Ejemplos: "X,1,-" (corredor) y "X,0,O" (Oeste retenido).
// Cada X vale CONFIRMACION_COORDINACION_MS: la computadora lo repite cada
// segundo y, si deja de hacerlo, vuelve solo el modo normal. Este comando no
// cambia ninguna luz: la lógica de control lo aplica con el candado.
void comandoCoordinacion() {
  const char* formato = "Formato: X,<0|1>,<-|accesos>";
  if (strlen(comando) < 5 || (comando[2] != '0' && comando[2] != '1') || comando[3] != ',') {
    enviarRespuesta(comando, false, formato);
    return;
  }

  bool retenidos[NUM_ACCESOS] = {false, false, false, false};
  const char* accesos = comando + 4;
  if (strcmp(accesos, "-") != 0) {
    for (const char* p = accesos; *p != '\0'; p++) {
      int8_t indice = NINGUNO;
      for (uint8_t a = 0; a < NUM_ACCESOS; a++) {
        if (*p == LETRA_ACCESO[a]) {
          indice = a;
        }
      }
      if (indice == NINGUNO || retenidos[indice]) {
        enviarRespuesta(comando, false, formato);   // letra desconocida o repetida
        return;
      }
      retenidos[indice] = true;
    }
  }

  bool corredor = comando[2] == '1';
  bool hayRetenidos = false;
  for (uint8_t a = 0; a < NUM_ACCESOS; a++) {
    if (retenidos[a]) {
      hayRetenidos = true;
    }
  }
  if (corredor && hayRetenidos) {
    enviarRespuesta(comando, false, "El corredor no se combina con retenciones");
    return;
  }

  corredorPedido = corredor;
  for (uint8_t a = 0; a < NUM_ACCESOS; a++) {
    retenido[a] = retenidos[a];
  }
  ultimaCoordinacionMs = millis();
  enviarRespuesta(comando, true, "Coordinacion aplicada");
}

// ==========================================================================
// 12. MENSAJES JSON (uno por línea)
// ==========================================================================

// Cada mensaje termina con un solo salto de línea (\n), como pide el protocolo.
void finDeMensaje() {
  Serial.print('\n');
}

// Escribe la letra del acceso, o "-" si es NINGUNO.
void escribirAcceso(int8_t acceso) {
  if (acceso == NINGUNO) {
    Serial.print('-');
  } else {
    Serial.print(LETRA_ACCESO[acceso]);
  }
}

// {"tipo":"estado","ms":…,"fase":…,"activo":…,"turno":…,"t":…,"luces":"VRRR",
//  "sensores":["100","000","000","000"],"ocup":[1,0,0,0],"fila":"SE","emerg":"-","manual":"-",
//  "corr":0,"ret":""}
// "t" = milisegundos que lleva la fase (o el turno) actual.
// "corr" = 1 si la computadora pide el corredor; "ret" = accesos retenidos
// ("" si no hay ninguno). Los dos vienen del último comando X (Fase 6).
void enviarEstado() {
  unsigned long ahora = millis();
  Serial.print(F("{\"tipo\":\"estado\",\"ms\":"));
  Serial.print(ahora);
  Serial.print(F(",\"fase\":\""));
  Serial.print(NOMBRE_FASE[faseActual]);
  Serial.print(F("\",\"activo\":\""));
  escribirAcceso(accesoActivo);
  Serial.print(F("\",\"turno\":\""));
  Serial.print(NOMBRE_TURNO[turnoActual]);
  Serial.print(F("\",\"t\":"));
  Serial.print(ahora - inicioFaseMs);

  Serial.print(F(",\"luces\":\""));
  for (uint8_t a = 0; a < NUM_ACCESOS; a++) {
    Serial.print(LETRA_COLOR[colorActual[a]]);
  }

  Serial.print(F("\",\"sensores\":["));
  for (uint8_t a = 0; a < NUM_ACCESOS; a++) {
    if (a > 0) {
      Serial.print(',');
    }
    Serial.print('"');
    for (uint8_t s = 0; s < NUM_SENSORES; s++) {
      Serial.print(sensorDetecta[a][s] ? '1' : '0');
    }
    Serial.print('"');
  }

  Serial.print(F("],\"ocup\":["));
  for (uint8_t a = 0; a < NUM_ACCESOS; a++) {
    if (a > 0) {
      Serial.print(',');
    }
    Serial.print(ocupacion(a));
  }

  Serial.print(F("],\"fila\":\""));
  for (uint8_t i = 0; i < largoFila; i++) {
    Serial.print(LETRA_ACCESO[fila[i]]);
  }
  Serial.print(F("\",\"emerg\":\""));
  escribirAcceso(emergenciaAcceso);
  Serial.print(F("\",\"manual\":\""));
  escribirAcceso(manualAcceso);
  Serial.print(F("\",\"corr\":"));
  Serial.print(corredorPedido ? 1 : 0);
  Serial.print(F(",\"ret\":\""));
  for (uint8_t a = 0; a < NUM_ACCESOS; a++) {
    if (retenido[a]) {
      Serial.print(LETRA_ACCESO[a]);
    }
  }
  Serial.print(F("\"}"));
  finDeMensaje();
}

// {"tipo":"fase","ms":…,"fase":"VERDE","activo":"N","turno":"NORMAL"}
// Al pasar a amarillo agrega por qué terminó el verde, por ejemplo:
// {"tipo":"fase","ms":…,"fase":"AMARILLO","activo":"N","turno":"NORMAL","fin":"SIN_DEMANDA"}
// En el corredor "activo" es "-": el verde lo tienen Este y Oeste.
void enviarFase(MotivoFin fin) {
  Serial.print(F("{\"tipo\":\"fase\",\"ms\":"));
  Serial.print(millis());
  Serial.print(F(",\"fase\":\""));
  Serial.print(NOMBRE_FASE[faseActual]);
  Serial.print(F("\",\"activo\":\""));
  escribirAcceso(accesoActivo);
  Serial.print(F("\",\"turno\":\""));
  Serial.print(NOMBRE_TURNO[turnoActual]);
  Serial.print('"');
  if (fin != FIN_NINGUNO) {
    Serial.print(F(",\"fin\":\""));
    Serial.print(NOMBRE_FIN[fin]);
    Serial.print('"');
  }
  Serial.print('}');
  finDeMensaje();
}

// {"tipo":"luz","ms":…,"acceso":"N","de":"V","a":"A"}
void enviarLuz(uint8_t acceso, uint8_t colorAnterior, uint8_t colorNuevo) {
  Serial.print(F("{\"tipo\":\"luz\",\"ms\":"));
  Serial.print(millis());
  Serial.print(F(",\"acceso\":\""));
  Serial.print(LETRA_ACCESO[acceso]);
  Serial.print(F("\",\"de\":\""));
  Serial.print(LETRA_COLOR[colorAnterior]);
  Serial.print(F("\",\"a\":\""));
  Serial.print(LETRA_COLOR[colorNuevo]);
  Serial.print(F("\"}"));
  finDeMensaje();
}

// {"tipo":"sensor","ms":…,"acceso":"N","sensor":1,"valor":1}
void enviarCambioSensor(uint8_t acceso, uint8_t sensor) {
  Serial.print(F("{\"tipo\":\"sensor\",\"ms\":"));
  Serial.print(millis());
  Serial.print(F(",\"acceso\":\""));
  Serial.print(LETRA_ACCESO[acceso]);
  Serial.print(F("\",\"sensor\":"));
  Serial.print(sensor + 1);   // 1 = S1, 2 = S2, 3 = S3
  Serial.print(F(",\"valor\":"));
  Serial.print(sensorDetecta[acceso][sensor] ? 1 : 0);
  Serial.print('}');
  finDeMensaje();
}

// {"tipo":"config","VMIN":6000,"VMAX":20000,"EXT":2000,"AMA":3000,"DES":1000,"MAN":8000,"EMG":10000}
void enviarConfiguracion() {
  Serial.print(F("{\"tipo\":\"config\""));
  for (uint8_t i = 0; i < NUM_PARAMETROS; i++) {
    Serial.print(F(",\""));
    Serial.print(PARAMETROS[i].nombre);
    Serial.print(F("\":"));
    Serial.print(*PARAMETROS[i].valor);
  }
  Serial.print('}');
  finDeMensaje();
}

// {"tipo":"resp","cmd":"M,N","ok":true,"msg":"..."}
// El comando se copia cambiando comillas y barras invertidas por '#', para
// que el JSON siempre sea válido.
void enviarRespuesta(const char* cmd, bool ok, const char* mensaje) {
  Serial.print(F("{\"tipo\":\"resp\",\"cmd\":\""));
  for (uint8_t i = 0; cmd[i] != '\0'; i++) {
    char c = cmd[i];
    if (c == '"' || c == '\\') {
      c = '#';
    }
    Serial.print(c);
  }
  Serial.print(F("\",\"ok\":"));
  if (ok) {
    Serial.print(F("true"));
  } else {
    Serial.print(F("false"));
  }
  Serial.print(F(",\"msg\":\""));
  Serial.print(mensaje);
  Serial.print(F("\"}"));
  finDeMensaje();
}
