# EnduraLogics — ARSL assessment implementation decisions

Development review only; no candidates may be selected or rejected based on these results.

## Fixed workflow
Operator/administrator sign-in → dashboard → candidate registration or selection (adult, CNIC, mobile, consent) → session mode → console pre-check → instructions, guided practice, then score for each selected module → review raw results.
Full battery order is fixed:
1. Determination Test
2. Signal Detection
3. Two-Hand Coordination
4. Time-Movement Anticipation
5. Cognitrone

Practice-only is single module; practice records are separate from scored records. The full battery has mandatory guided practice/examples before each scored module. Operator confirms readiness before each module.

## ZBA practice feedback (user decision, 20 December 2026)
When the candidate presses GREEN to estimate crossing time, retain that timestamp. During practice feedback show an orange dot at the ball's calculated position at that exact press time (not just at the target line), and the actual target-crossing dot in green. Show the signed early/late timing difference in seconds. For a late estimate beyond the canvas, zoom the feedback view to show the extrapolated location. During scored trials, do not show either dot or the correctness feedback. If no response, do not invent an estimate marker. Maintain compact sinusoidal waves, an endpoint at a crest/trough, wider travel and the faster final trial progression from ZBA v7.

## Hardware review v10
Physical console or explicit keyboard mode; no board name in operator interface. Shared serial port and precheck. Prototype legacy serial format is an assumption until Arduino source is supplied. Signal: 480 x 2.5-second intervals, 40 targets, 20 minutes; short gaps mixed with longer gaps. Existing module models and provisional Cognitrone rules preserved. Review reports and encrypted same-account backup available to administrators. Actual hardware, build, recovery, norms and release acceptance remain pending.

## Hardware review v11 — firmware alignment
The supplied STM32F401CCU6 sketch v1.1 uses timestamped four-field ASCII CDC messages, rather than the assumed untimestamped v10 format. Updated strict parser, startup-message handling, raw device timestamp capture, and fail-closed interruption policy. No scoring formulas or interface branding changed. Hardware and Windows build verification remain required.

## v12 candidate categories and storage
Department is retired from the workspace, not deleted from the encrypted schema. Preserve legacy values. General, Drivers, Crane Operators and Heavy Equipment Operators remain category labels until approved norms are supplied. Current category displayed on exports must not be mistaken for a historical norm snapshot. Admin storage inspection uses live SQLite page and file measurements and available disk space. No synthetic test data are inserted into the actual user database.

## v14 confirmed workflow
No automatic login or assessment grant expiry. Explicit operator sign-out, application closure and account authorization revocation remain. Operator can skip guided practice in a full battery; practice never counts toward scored results. Esc during practice requests return to instructions; during scored testing requests termination of the battery with a reason. Existing module timing, sequence, stimuli, counts and scoring model files remain unchanged. Operator interruptions require hardware and scoring validation before production; all reports retain development status.
