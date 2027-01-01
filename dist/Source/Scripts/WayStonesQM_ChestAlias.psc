; Way Stones Quest Markers
; Copyright (C) 2027 LINDECKER Charles
;
; This program is free software: you can redistribute it and/or modify it under the terms of the GNU General
; Public License as published by the Free Software Foundation, either version 3 of the License, or (at your
; option) any later version. This program is distributed in the hope that it will be useful, but WITHOUT ANY
; WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
; GNU General Public License for more details: <https://www.gnu.org/licenses/>.

Scriptname WayStonesQM_ChestAlias extends ReferenceAlias
{One per way stone chest in the tracker quest: tells WayStonesQM_Tracker when the player opens it.}

; Position of the way stone in the arrays of WayStonesQM_Tracker.
Int Property Index Auto

Event OnLockStateChanged()
	ReportUnlocked()
EndEvent

Event OnOpen(ObjectReference akActionRef)
	If akActionRef == Game.GetPlayer()
		ReportUnlocked()
	EndIf
EndEvent

; Also received when the player starts picking the lock: the chest is still locked then.
Event OnActivate(ObjectReference akActionRef)
	If akActionRef == Game.GetPlayer()
		ReportUnlocked()
	EndIf
EndEvent

Function ReportUnlocked()
	ObjectReference chest = GetReference()
	If chest && !chest.IsLocked()
		(GetOwningQuest() As WayStonesQM_Tracker).OnStoneFound(Index)
	EndIf
EndFunction
