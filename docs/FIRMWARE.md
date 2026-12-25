# Firmware (response console)

Sketch: `firmware\black_pill_code\black_pill_code.ino` (firmware V1.1).

## Board and tools

* Board: STM32F401CCU6 Black Pill.
* Tool: Arduino IDE with the STM32duino core.
* In the IDE, set the USB support option so that `Serial` is USB CDC (virtual COM port). Without it `Serial` is a hardware UART and nothing appears on USB.
* Write down the core version and upload method you actually used in the Change Record when you flash. They are not recorded in the tree yet.

## Inputs

Nine buttons, active low, 10k pull up to 3.3 V, button to ground, 10 ms debounce, interrupt on each edge:

| Name | Pin | Name | Pin |
| --- | --- | --- | --- |
| Red | PB10 | AudioHigh | PA5 |
| Green | PA1 | AudioLow | PA6 |
| Blue | PA2 | PedalL | PA7 |
| Yellow | PA3 | PedalR | PA8 |
| White | PA4 | | |

Joystick X is on PB0 and joystick Y is on PB1 (12 bit ADC, 8 sample average, 100 Hz). The heartbeat LED is on PC13.

## Serial lines (text, one per line)

* `E,<Name>,P,<micros>` button pressed
* `E,<Name>,R,<micros>` button released
* `J,<x>,<y>,<micros>` joystick sample

The last number is the console time in microseconds. The host parser is `src\PsychomotorTesting.Desktop\Hardware\ConsoleProtocol.cs`. Any change to these lines needs a matching change on the host and a run of the ConsoleProtocol self test.

## Known limits

* The console sends only changes. A control held when the port opens is not reported.
* There is no watchdog.
