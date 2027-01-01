; Way Stones Quest Markers
; Copyright (C) 2027 LINDECKER Charles
;
; This program is free software: you can redistribute it and/or modify it under the terms of the GNU General
; Public License as published by the Free Software Foundation, either version 3 of the License, or (at your
; option) any later version. This program is distributed in the hope that it will be useful, but WITHOUT ANY
; WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
; GNU General Public License for more details: <https://www.gnu.org/licenses/>.

Scriptname WayStonesQM_Tracker extends Quest
{Knows which way stones are found and runs the quest of each region, unlocked by the first way stone opened there or from the MCM.}

; A way stone is found once its chest is opened, and stays found. Events and choices made in the MCM are only recorded;
; OnUpdate, which the engine never runs while a menu is open, brings the quests in line with them. That pass can run at
; any time and as often as needed: it only changes what differs.
;
; Nothing of Hunt For The Way Stones is edited. It has no quest, script nor counter: the state of its chests is all there
; is to read. Each holds one Way Stone Note and never refills.
;
; Every property is set by the generator. Chests, ChestIds, StoneRegions, Objectives and Places are parallel arrays, the
; way stones of a region in a row. A save keeps the values it first got: they must not change between releases, so the
; version lives in Version().

Quest[] Property RegionQuests Auto
ObjectReference[] Property Chests Auto

Int[] Property ChestIds Auto
{FormIDs of Chests, to look for a chest the game did not keep loaded.}

Int[] Property StoneRegions Auto
{Index in RegionQuests of the region of each way stone.}

Int[] Property Objectives Auto
{Objective of each way stone in the quest of its region.}

Location[] Property Places Auto
Book Property WayStoneNote Auto
Message Property WelcomeMessage Auto
Message Property MissingMessage Auto

; Choices made in the MCM. For each region: 0 follows the finds, 1 shown, 2 hidden.
Bool questsEnabled = True
Bool autoUnlock = True
Int[] choices

; State.
Bool[] found
Bool[] unticked
Bool[] completed
Int recognisedCount
Int missingReported
Bool welcomed
Bool scanPending
Bool busy

; Names shown by the MCM, read outside the menu: each comes from a native call that may wait for the next frame.
String[] placeNames
Bool ready

Event OnInit()
	If !found
		choices = new Int[5]
		completed = new Bool[5]
		found = new Bool[16]
		unticked = new Bool[16]
		placeNames = new String[16]
	EndIf
	scanPending = True
	RegisterForSingleUpdate(5.0)
EndEvent

; Called by WayStonesQM_PlayerAlias on every save load.
Function OnGameLoaded()
	busy = False
	scanPending = True
	RegisterForSingleUpdate(5.0)
EndFunction

; Called by WayStonesQM_ChestAlias.
Function OnStoneFound(Int aiStone)
	If found && !found[aiStone]
		found[aiStone] = True
		unticked[aiStone] = False
		RegisterForSingleUpdate(1.0)
	EndIf
EndFunction

; Called by WayStonesQM_PlayerAlias.
Function OnNoteTaken(ObjectReference akChest)
	Int i = 0
	While i < Chests.Length
		If ChestOf(i) == akChest
			OnStoneFound(i)
			Return
		EndIf
		i += 1
	EndWhile
EndFunction

Event OnUpdate()
	If busy
		RegisterForSingleUpdate(1.0)
		Return
	EndIf
	busy = True
	If scanPending
		scanPending = False
		ReadNames()
		ScanStones()
		ready = True
	EndIf

	Int region = 0
	While region < RegionQuests.Length
		ApplyRegion(region)
		region += 1
	EndWhile

	If !welcomed
		Welcome()
	EndIf
	busy = False
	ReportMissing()
EndEvent

; Shown once. The introduction of a new game hides the HUD and disables the menus: the message waits.
Function Welcome()
	If TotalFound() == found.Length
		welcomed = True
	ElseIf Game.IsMenuControlsEnabled()
		welcomed = True
		WelcomeMessage.Show()
	Else
		RegisterForSingleUpdate(10.0)
	EndIf
EndFunction

; Shown once per number of way stones missing. A message box returns once closed, so this comes last in the pass.
Function ReportMissing()
	Int missing = Chests.Length - recognisedCount
	If missing != missingReported
		missingReported = missing
		If missing > 0
			MissingMessage.Show(missing)
		EndIf
	EndIf
EndFunction

; Version of the mod, checked against the generator by the build.
String Function Version()
	Return "0.1.0"
EndFunction

; ---------------------------------------------------------------------------------------------------------------------
; Way stones

; None when the loaded HuntForTheWayStones.esp does not hold this chest, or while the game keeps it unloaded.
ObjectReference Function ChestOf(Int aiStone)
	If Chests[aiStone]
		Return Chests[aiStone]
	EndIf
	Return Game.GetFormFromFile(ChestIds[aiStone], "HuntForTheWayStones.esp") As ObjectReference
EndFunction

; Finds the way stones opened before this mod was installed: their chest no longer holds its note. The player keeps the
; notes, in principle: more chests without a note than notes carried, and a chest must also be unlocked to count. A way
; stone unticked in the MCM stays so until its chest is opened again.
Function ScanStones()
	Bool[] emptied = new Bool[16]
	Bool[] unlocked = new Bool[16]
	Int emptiedCount = 0
	Int count = 0
	Int i = 0
	While i < Chests.Length
		ObjectReference chest = ChestOf(i)
		If chest
			count += 1
			FollowChest(i, chest)
			If chest.GetItemCount(WayStoneNote) == 0
				emptied[i] = True
				emptiedCount += 1
				unlocked[i] = !chest.IsLocked()
			EndIf
		EndIf
		i += 1
	EndWhile
	recognisedCount = count

	Bool notesMatch = emptiedCount <= Game.GetPlayer().GetItemCount(WayStoneNote)
	i = 0
	While i < Chests.Length
		If emptied[i] && !unticked[i] && (notesMatch || unlocked[i])
			found[i] = True
		EndIf
		i += 1
	EndWhile
EndFunction

; The game fills the forced aliases when their quest starts: one started while its chest was missing would never follow
; it, nor show a marker. Alias 0 of this quest is the player; those of a region quest are in the order of its objectives.
Function FollowChest(Int aiStone, ObjectReference akChest)
	FillAlias(Self, aiStone + 1, akChest)
	Quest regionQuest = RegionQuests[StoneRegions[aiStone]]
	If regionQuest.IsRunning()
		FillAlias(regionQuest, Objectives[aiStone] / 10 - 1, akChest)
	EndIf
EndFunction

Function FillAlias(Quest akQuest, Int aiAlias, ObjectReference akChest)
	ReferenceAlias chestAlias = akQuest.GetAlias(aiAlias) As ReferenceAlias
	If chestAlias
		chestAlias.ForceRefIfEmpty(akChest)
	EndIf
EndFunction

Function ReadNames()
	Int i = 0
	While i < Places.Length
		If Places[i]
			placeNames[i] = Places[i].GetName()
		EndIf
		i += 1
	EndWhile
EndFunction

Int Function SizeOf(Int aiRegion)
	Int count = 0
	Int i = StoneRegions.Find(aiRegion)
	While i < StoneRegions.Length && StoneRegions[i] == aiRegion
		count += 1
		i += 1
	EndWhile
	Return count
EndFunction

Int Function FoundIn(Int aiRegion)
	Int count = 0
	Int i = StoneRegions.Find(aiRegion)
	While i < StoneRegions.Length && StoneRegions[i] == aiRegion
		If found[i]
			count += 1
		EndIf
		i += 1
	EndWhile
	Return count
EndFunction

Int Function TotalFound()
	Int count = 0
	Int i = 0
	While i < found.Length
		If found[i]
			count += 1
		EndIf
		i += 1
	EndWhile
	Return count
EndFunction

; ---------------------------------------------------------------------------------------------------------------------
; Region quests

Function ApplyRegion(Int aiRegion)
	Quest regionQuest = RegionQuests[aiRegion]
	completed[aiRegion] = regionQuest.IsCompleted()
	If completed[aiRegion]
		Return
	EndIf

	Bool shown = questsEnabled && IsRegionShown(aiRegion)
	If regionQuest.IsRunning()
		If shown
			UpdateQuest(regionQuest, aiRegion)
		Else
			HideQuest(regionQuest, aiRegion)
		EndIf
	ElseIf shown && FoundIn(aiRegion) < SizeOf(aiRegion)
		StartQuest(regionQuest, aiRegion)
	EndIf
EndFunction

; Start resets the stages and objectives left by an earlier run: the region quests are not Run Once.
Function StartQuest(Quest akQuest, Int aiRegion)
	Int tries = 0
	While akQuest.IsStopping() && tries < 50
		Utility.Wait(0.1)
		tries += 1
	EndWhile
	If !akQuest.Start()
		Return
	EndIf

	akQuest.SetStage(10)
	ShowObjectives(akQuest, aiRegion, True)
	akQuest.SetActive()
	UpdateQuest(akQuest, aiRegion)
EndFunction

Function UpdateQuest(Quest akQuest, Int aiRegion)
	Int i = StoneRegions.Find(aiRegion)
	While i < StoneRegions.Length && StoneRegions[i] == aiRegion
		If akQuest.IsObjectiveCompleted(Objectives[i]) != found[i]
			akQuest.SetObjectiveCompleted(Objectives[i], found[i])
			If !found[i]
				akQuest.SetObjectiveDisplayed(Objectives[i], True, True)
			EndIf
		EndIf
		i += 1
	EndWhile
	If FoundIn(aiRegion) == SizeOf(aiRegion)
		akQuest.SetStage(100)
		akQuest.Stop()
		completed[aiRegion] = True
	EndIf
EndFunction

; The objectives are hidden first: a quest stopped before its completion must leave nothing in the journal.
Function HideQuest(Quest akQuest, Int aiRegion)
	akQuest.SetActive(False)
	ShowObjectives(akQuest, aiRegion, False)
	akQuest.Stop()
EndFunction

Function ShowObjectives(Quest akQuest, Int aiRegion, Bool abShow)
	Int i = StoneRegions.Find(aiRegion)
	While i < StoneRegions.Length && StoneRegions[i] == aiRegion
		akQuest.SetObjectiveDisplayed(Objectives[i], abShow)
		i += 1
	EndWhile
EndFunction

; ---------------------------------------------------------------------------------------------------------------------
; MCM

; Whether the way stones were counted and the names read at least once.
Bool Function IsReady()
	Return ready
EndFunction

String[] Function PlaceTitles()
	Return placeNames
EndFunction

Int Function RegionOf(Int aiStone)
	Return StoneRegions[aiStone]
EndFunction

; Way stones present in the loaded HuntForTheWayStones.esp, out of 16.
Int Function TotalRecognised()
	Return recognisedCount
EndFunction

Bool Function QuestsShown()
	Return questsEnabled
EndFunction

Function ShowQuests(Bool abShow)
	questsEnabled = abShow
	ApplySoon()
EndFunction

Bool Function UnlocksOnFirstFind()
	Return autoUnlock
EndFunction

Function UnlockOnFirstFind(Bool abUnlock)
	autoUnlock = abUnlock
	ApplySoon()
EndFunction

Bool Function IsRegionShown(Int aiRegion)
	If choices[aiRegion] == 0
		Return autoUnlock && FoundIn(aiRegion) > 0
	EndIf
	Return choices[aiRegion] == 1
EndFunction

Function ShowRegion(Int aiRegion, Bool abShow)
	If abShow
		choices[aiRegion] = 1
	Else
		choices[aiRegion] = 2
	EndIf
	ApplySoon()
EndFunction

Function ShowAllRegions(Bool abShow)
	Int i = 0
	While i < choices.Length
		ShowRegion(i, abShow)
		i += 1
	EndWhile
EndFunction

Function ForgetChoices()
	Int i = 0
	While i < choices.Length
		choices[i] = 0
		i += 1
	EndWhile
	ApplySoon()
EndFunction

; Whether the quest of the region ended: its way stones can no longer be unticked.
Bool Function IsRegionCompleted(Int aiRegion)
	Return completed[aiRegion]
EndFunction

Bool Function IsFound(Int aiStone)
	Return found[aiStone]
EndFunction

Function MarkFound(Int aiStone, Bool abFound)
	found[aiStone] = abFound
	unticked[aiStone] = !abFound
	ApplySoon()
EndFunction

; Runs once the menu is closed. A scan still pending stays pending and runs with it.
Function ApplySoon()
	RegisterForSingleUpdate(0.1)
EndFunction
