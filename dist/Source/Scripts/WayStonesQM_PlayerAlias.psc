; Way Stones Quest Markers
; Copyright (C) 2027 LINDECKER Charles
;
; This program is free software: you can redistribute it and/or modify it under the terms of the GNU General
; Public License as published by the Free Software Foundation, either version 3 of the License, or (at your
; option) any later version. This program is distributed in the hope that it will be useful, but WITHOUT ANY
; WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
; GNU General Public License for more details: <https://www.gnu.org/licenses/>.

Scriptname WayStonesQM_PlayerAlias extends ReferenceAlias
{Player alias of the tracker quest: forwards save loads and the notes taken from way stone chests to WayStonesQM_Tracker.}

Book Property WayStoneNote Auto

Event OnInit()
	AddInventoryEventFilter(WayStoneNote)
EndEvent

Event OnPlayerLoadGame()
	(GetOwningQuest() As WayStonesQM_Tracker).OnGameLoaded()
EndEvent

; Works even if the alias of the chest is empty: the chest the note comes from is loaded.
Event OnItemAdded(Form akBaseItem, Int aiItemCount, ObjectReference akItemReference, ObjectReference akSourceContainer)
	If akBaseItem == WayStoneNote && akSourceContainer
		(GetOwningQuest() As WayStonesQM_Tracker).OnNoteTaken(akSourceContainer)
	EndIf
EndEvent
