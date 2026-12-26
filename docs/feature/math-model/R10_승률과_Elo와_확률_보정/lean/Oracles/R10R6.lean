import Oracles.Wire
import Oracles.Generate

open MatchStatistics

def main : List String → IO UInt32 := Conformance.oracleMain Wire.calibrationCodec Generate.genPredictions IsCalibration
