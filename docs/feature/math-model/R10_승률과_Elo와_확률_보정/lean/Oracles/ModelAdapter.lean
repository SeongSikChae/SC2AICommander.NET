import Oracles.Wire

open MatchStatistics

def runModel {I O : Type} (codec : Conformance.Codec I O) (model : I → O) (showOutput : O → String)
    (inFile outFile : String) : IO UInt32 := do
  try
    let mut text := ""
    for line in ← IO.FS.lines inFile do
      match codec.parseInput line with
      | some x => text := text ++ showOutput (model x) ++ "\n"
      | none =>
        IO.eprintln s!"cannot be parsed: {line}"
        return 2
    IO.FS.writeFile outFile text
    return 0
  catch e =>
    IO.eprintln s!"failed: {e}"
    return 2

/-- Runs the model where an implementation would run: `<requirement> <input-file> <output-file>`. -/
def main : List String → IO UInt32
  | ["R10-R1", i, o] => runModel Wire.rateCodec rate (Wire.showOption Wire.showFraction) i o
  | ["R10-R2", i, o] => runModel Wire.intervalCodec interval (Wire.showOption Wire.showInterval) i o
  | ["R10-R3", i, o] => runModel Wire.verdictCodec verdict (Wire.showOption Wire.showVerdict) i o
  | ["R10-R4", i, o] => runModel Wire.expectedCodec expected Wire.showFraction i o
  | ["R10-R5", i, o] => runModel Wire.updateCodec update Wire.showRatings i o
  | ["R10-R6", i, o] => runModel Wire.calibrationCodec calibration Wire.showCalibration i o
  | _ => do
    IO.eprintln "usage: <requirement> <input-file> <output-file>"
    return 2
