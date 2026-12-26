import Oracles.Wire
import Oracles.Generate

open CombatPower

def main : List String → IO UInt32 := Conformance.oracleMain Wire.forecastCodec Generate.genBattle IsForecast
