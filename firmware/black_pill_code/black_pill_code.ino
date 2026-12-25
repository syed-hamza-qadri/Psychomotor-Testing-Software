
/*
  ENDURALOGICS PROTOTYPE — STM32 FIRMWARE V1.1

  Board: STM32F401CCU6 Black Pill
  Framework: STM32duino / Arduino IDE

  Features:
    - 9 active-LOW digital button inputs
    - EXTI interrupt detection
    - 10 ms button debouncing
    - Press and release events
    - 2 joystick ADC channels
    - 12-bit ADC resolution
    - 100 Hz joystick sampling
    - USB CDC serial communication
    - Onboard heartbeat LED

  Serial Protocol:

    E,Red,P,123456
    E,Red,R,145678
    E,Green,P,234567
    J,2048,2070,345678

  E = Button event
  P = Pressed
  R = Released
  J = Joystick data

  Last number = STM32 timestamp (microseconds)
*/

// ========================================
// 1. PIN CONFIGURATION
// ========================================

const uint32_t BTN_PINS[9] = {
  PB10,   // Red
  PA1,    // Green
  PA2,    // Blue
  PA3,    // Yellow
  PA4,    // White
  PA5,    // AudioHigh
  PA6,    // AudioLow
  PA7,    // PedalL
  PA8     // PedalR
};

const char* const BTN_NAMES[9] = {
  "Red",
  "Green",
  "Blue",
  "Yellow",
  "White",
  "AudioHigh",
  "AudioLow",
  "PedalL",
  "PedalR"
};

const uint32_t JOY_X_PIN = PB0;
const uint32_t JOY_Y_PIN = PB1;

const uint32_t LED_PIN = PC13;


// ========================================
// 2. SETTINGS
// ========================================

const uint8_t BUTTON_COUNT = 9;

// Your wiring:
// 10k pull-up to 3.3V
// Button connected to GND
const uint8_t PRESSED_LEVEL = LOW;

// Button must settle for 10 ms
const uint32_t DEBOUNCE_US = 10000UL;

// Joystick reporting every 10 ms = 100 Hz
const uint32_t JOY_PERIOD_MS = 10UL;

// ADC averaging
const uint8_t JOY_SAMPLES = 8;

// USB connection wait
const uint32_t USB_WAIT_MS = 1500UL;


// ========================================
// 3. INTERRUPT VARIABLES
// ========================================

volatile uint32_t firstEdgeUs[BUTTON_COUNT] = {};
volatile uint8_t edgePending[BUTTON_COUNT] = {};

uint8_t stableLevel[BUTTON_COUNT];


// ========================================
// 4. BUTTON INTERRUPT HANDLING
// ========================================

void buttonEdge(uint8_t index) {

  if (!edgePending[index]) {

    firstEdgeUs[index] = micros();

    edgePending[index] = 1;
  }
}


// Individual ISRs

#define BUTTON_ISR(N) \
  void buttonISR##N() { buttonEdge(N); }

BUTTON_ISR(0)
BUTTON_ISR(1)
BUTTON_ISR(2)
BUTTON_ISR(3)
BUTTON_ISR(4)
BUTTON_ISR(5)
BUTTON_ISR(6)
BUTTON_ISR(7)
BUTTON_ISR(8)


// ISR function table

void (* const ISR_TABLE[BUTTON_COUNT])() = {
  buttonISR0,
  buttonISR1,
  buttonISR2,
  buttonISR3,
  buttonISR4,
  buttonISR5,
  buttonISR6,
  buttonISR7,
  buttonISR8
};


// ========================================
// 5. ADC FUNCTION
// ========================================

uint16_t readAverageADC(uint32_t pin) {

  uint32_t sum = 0;

  for (uint8_t n = 0; n < JOY_SAMPLES; n++) {

    sum += analogRead(pin);
  }

  return (uint16_t)(sum / JOY_SAMPLES);
}


// ========================================
// 6. SEND BUTTON EVENT
// ========================================

void printButtonEvent(
  uint8_t index,
  bool pressed,
  uint32_t timestamp
) {

  if (!Serial) return;

  Serial.print("E,");

  Serial.print(BTN_NAMES[index]);

  Serial.print(",");

  Serial.print(pressed ? "P" : "R");

  Serial.print(",");

  Serial.println(timestamp);
}


// ========================================
// 7. BUTTON DEBOUNCING
// ========================================

void processButtons() {

  for (uint8_t i = 0; i < BUTTON_COUNT; i++) {

    uint32_t timestamp;
    uint8_t currentLevel;
    bool accepted = false;

    noInterrupts();

    if (edgePending[i]) {

      timestamp = firstEdgeUs[i];

      if (
        (uint32_t)(micros() - timestamp)
          >= DEBOUNCE_US
      ) {

        currentLevel = digitalRead(BTN_PINS[i]);

        edgePending[i] = 0;

        if (currentLevel != stableLevel[i]) {

          stableLevel[i] = currentLevel;

          accepted = true;
        }
      }
    }

    interrupts();

    if (accepted) {

      bool pressed =
        (currentLevel == PRESSED_LEVEL);

      printButtonEvent(
        i,
        pressed,
        timestamp
      );
    }
  }
}


// ========================================
// 8. JOYSTICK READING
// ========================================

void processJoysticks() {

  static uint32_t previousMs = 0;

  uint32_t now = millis();

  if (
    (uint32_t)(now - previousMs)
      < JOY_PERIOD_MS
  ) {
    return;
  }

  previousMs = now;

  uint16_t x = readAverageADC(JOY_X_PIN);

  uint16_t y = readAverageADC(JOY_Y_PIN);

  uint32_t timestamp = micros();

  if (!Serial) return;

  Serial.print("J,");

  Serial.print(x);

  Serial.print(",");

  Serial.print(y);

  Serial.print(",");

  Serial.println(timestamp);
}


// ========================================
// 9. HEARTBEAT LED
// ========================================

void processHeartbeat() {

  static uint32_t previousMs = 0;

  static bool ledOn = false;

  uint32_t now = millis();

  if (
    (uint32_t)(now - previousMs) >= 500UL
  ) {

    previousMs = now;

    ledOn = !ledOn;

    // PC13 LED is active-LOW

    digitalWrite(
      LED_PIN,
      ledOn ? LOW : HIGH
    );
  }
}


// ========================================
// 10. SETUP
// ========================================

void setup() {

  // Onboard LED
  pinMode(LED_PIN, OUTPUT);

  digitalWrite(LED_PIN, HIGH);


  // Configure all nine buttons
  for (uint8_t i = 0; i < BUTTON_COUNT; i++) {

    // Compatible with external 10k pull-ups.
    // Also keeps unconnected PedalL (PA7)
    // from floating.
    pinMode(BTN_PINS[i], INPUT_PULLUP);

    stableLevel[i] =
      digitalRead(BTN_PINS[i]);

    edgePending[i] = 0;
  }


  // 12-bit ADC
  analogReadResolution(12);


  // Configure interrupts
  for (uint8_t i = 0; i < BUTTON_COUNT; i++) {

    attachInterrupt(
      digitalPinToInterrupt(BTN_PINS[i]),
      ISR_TABLE[i],
      CHANGE
    );
  }


  // Start USB CDC serial
  Serial.begin(115200);

  uint32_t waitStart = millis();

  while (
    !Serial &&
    (uint32_t)(millis() - waitStart)
      < USB_WAIT_MS
  ) {

    processButtons();

    processHeartbeat();
  }


  if (Serial) {

    Serial.println(
      "READY,EnduraLogics,v1.1"
    );

    Serial.println(
      "FORMAT,E,<name>,<P|R>,<micros>"
    );

    Serial.println(
      "FORMAT,J,<x>,<y>,<micros>"
    );
  }
}


// ========================================
// 11. MAIN LOOP
// ========================================

void loop() {

  // Read button events
  processButtons();

  // Read both joysticks
  processJoysticks();

  // Blink onboard LED
  processHeartbeat();
}
