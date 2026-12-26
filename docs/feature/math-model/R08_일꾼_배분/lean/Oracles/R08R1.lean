import Oracles.Wire
import Oracles.Generate

open WorkerAssignment

def main : List String → IO UInt32 := Conformance.oracleMain Wire.assignmentCodec Generate.genEconomy IsBest
