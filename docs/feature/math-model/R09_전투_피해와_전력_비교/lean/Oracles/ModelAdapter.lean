import Oracles.Wire

open CombatPower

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
  | ["R09-R1", i, o] => runModel Wire.lossCodec loss Wire.showLoss i o
  | ["R09-R2", i, o] => runModel Wire.killCodec kill Wire.showKill i o
  | ["R09-R3", i, o] => runModel Wire.forecastCodec forecast Wire.showForecast i o
  | _ => do
    IO.eprintln "usage: <requirement> <input-file> <output-file>"
    return 2
