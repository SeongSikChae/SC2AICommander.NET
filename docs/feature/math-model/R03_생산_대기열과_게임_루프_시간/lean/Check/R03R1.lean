import ProductionTiming.Finish
import Oracles.R03R1
import Conformance.Link

#require_relation «R03-R1» ProductionTiming.IsFinish ProductionTiming.finishLoop
#require_oracle main «R03-R1»
