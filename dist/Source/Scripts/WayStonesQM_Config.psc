; Way Stones Quest Markers
; Copyright (C) 2027 LINDECKER Charles
;
; This program is free software: you can redistribute it and/or modify it under the terms of the GNU General
; Public License as published by the Free Software Foundation, either version 3 of the License, or (at your
; option) any later version. This program is distributed in the hope that it will be useful, but WITHOUT ANY
; WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
; GNU General Public License for more details: <https://www.gnu.org/licenses/>.

Scriptname WayStonesQM_Config extends SKI_ConfigBase
{SkyUI configuration menu: which regions have a quest, how they unlock, and the way stones found.}

; SkyUI shows a page only once OnPageReset returns: the pages only read what WayStonesQM_Tracker computed outside the
; menu. The $ texts come from Interface/translations/WayStonesQuestMarkers_<language>.txt; the names of the places are
; already in the language of the game.

WayStonesQM_Tracker Property Tracker Auto

Int questModeOption
Int autoUnlockOption
Int unlockAllOption
Int hideAllOption
Int automaticOption
Int recognisedOption
Int[] regionOptions
Int[] stoneOptions

; Title of each region with its count, in the order of WayStonesQM_Tracker.
String[] regionTitles

Int Function GetVersion()
	Return 1
EndFunction

Event OnConfigInit()
	ModName = "Way Stones Quest Markers"
	Pages = new String[2]
	Pages[0] = "$WQM_PageRegions"
	Pages[1] = "$WQM_PageStones"
EndEvent

Event OnPageReset(String a_page)
	questModeOption = -1
	autoUnlockOption = -1
	unlockAllOption = -1
	hideAllOption = -1
	automaticOption = -1
	recognisedOption = -1
	regionOptions = new Int[5]
	stoneOptions = new Int[16]
	regionTitles = new String[5]
	regionTitles[0] = "$WQM_Region_haafingar"
	regionTitles[1] = "$WQM_Region_hjaalmarchPale"
	regionTitles[2] = "$WQM_Region_reachWhiterun"
	regionTitles[3] = "$WQM_Region_falkreath"
	regionTitles[4] = "$WQM_Region_eastmarchRift"
	SetCursorFillMode(TOP_TO_BOTTOM)
	If !Tracker.IsReady()
		AddTextOption("$WQM_NotReady", "", OPTION_FLAG_DISABLED)
	Else
		CountRegions()
		If a_page == "$WQM_PageStones"
			ShowStonesPage()
		Else
			ShowRegionsPage()
		EndIf
	EndIf
EndEvent

; SkyUI puts the text between braces in the {} slot of the translation.
Function CountRegions()
	Int i = 0
	While i < regionTitles.Length
		regionTitles[i] = regionTitles[i] + "{" + Tracker.FoundIn(i) + "/" + Tracker.SizeOf(i) + "}"
		i += 1
	EndWhile
EndFunction

Function ShowRegionsPage()
	Bool questsShown = Tracker.QuestsShown()
	Int questFlag = OPTION_FLAG_NONE
	If !questsShown
		questFlag = OPTION_FLAG_DISABLED
	EndIf

	AddHeaderOption("$WQM_HeaderQuests")
	questModeOption = AddToggleOption("$WQM_QuestMode", questsShown)
	autoUnlockOption = AddToggleOption("$WQM_AutoUnlock", Tracker.UnlocksOnFirstFind(), questFlag)
	unlockAllOption = AddTextOption("$WQM_UnlockAll", "", questFlag)
	hideAllOption = AddTextOption("$WQM_HideAll", "", questFlag)
	automaticOption = AddTextOption("$WQM_Automatic", "", questFlag)
	AddEmptyOption()
	AddHeaderOption("$WQM_HeaderStatus")
	AddTextOption("$WQM_Found", Tracker.TotalFound() + " / 16", OPTION_FLAG_DISABLED)
	recognisedOption = AddTextOption("$WQM_Recognised", Tracker.TotalRecognised() + " / 16")
	AddTextOption("$WQM_Version", Tracker.Version(), OPTION_FLAG_DISABLED)

	SetCursorPosition(1)
	AddHeaderOption("$WQM_HeaderRegions")
	Int i = 0
	While i < regionTitles.Length
		If Tracker.FoundIn(i) == Tracker.SizeOf(i)
			regionOptions[i] = AddTextOption(regionTitles[i], "$WQM_Completed", OPTION_FLAG_DISABLED)
		Else
			regionOptions[i] = AddToggleOption(regionTitles[i], Tracker.IsRegionShown(i), questFlag)
		EndIf
		i += 1
	EndWhile
EndFunction

; The places of a region stay hidden until it is unlocked. Three regions in the left column, two in the right one.
Function ShowStonesPage()
	String[] places = Tracker.PlaceTitles()
	Int region = -1
	Int i = 0
	While i < places.Length
		If Tracker.RegionOf(i) != region
			If region == 2
				SetCursorPosition(1)
			ElseIf region >= 0
				AddEmptyOption()
			EndIf
			region = Tracker.RegionOf(i)
			AddHeaderOption(regionTitles[region])
		EndIf

		If Tracker.IsRegionCompleted(region)
			stoneOptions[i] = AddToggleOption(places[i], Tracker.IsFound(i), OPTION_FLAG_DISABLED)
		ElseIf Tracker.IsFound(i) || Tracker.IsRegionShown(region)
			stoneOptions[i] = AddToggleOption(places[i], Tracker.IsFound(i))
		Else
			AddTextOption("$WQM_UnknownPlace", "")
			stoneOptions[i] = -1
		EndIf
		i += 1
	EndWhile
EndFunction

Event OnOptionHighlight(Int a_option)
	If CurrentPage == "$WQM_PageStones"
		If stoneOptions.Find(a_option) >= 0
			SetInfoText("$WQM_StoneInfo")
		Else
			SetInfoText("$WQM_UnknownInfo")
		EndIf
	ElseIf a_option == questModeOption
		SetInfoText("$WQM_QuestModeInfo")
	ElseIf a_option == autoUnlockOption
		SetInfoText("$WQM_AutoUnlockInfo")
	ElseIf a_option == unlockAllOption
		SetInfoText("$WQM_UnlockAllInfo")
	ElseIf a_option == hideAllOption
		SetInfoText("$WQM_HideAllInfo")
	ElseIf a_option == automaticOption
		SetInfoText("$WQM_AutomaticInfo")
	ElseIf a_option == recognisedOption
		SetInfoText("$WQM_RecognisedInfo")
	ElseIf regionOptions.Find(a_option) >= 0
		SetInfoText("$WQM_RegionInfo")
	EndIf
EndEvent

Event OnOptionSelect(Int a_option)
	If CurrentPage == "$WQM_PageStones"
		Int stone = stoneOptions.Find(a_option)
		If stone >= 0
			Tracker.MarkFound(stone, !Tracker.IsFound(stone))
			SetToggleOptionValue(a_option, Tracker.IsFound(stone))
		EndIf
		Return
	EndIf

	If a_option == questModeOption
		Tracker.ShowQuests(!Tracker.QuestsShown())
		ForcePageReset()
	ElseIf a_option == autoUnlockOption
		Tracker.UnlockOnFirstFind(!Tracker.UnlocksOnFirstFind())
		ForcePageReset()
	ElseIf a_option == unlockAllOption
		Tracker.ShowAllRegions(True)
		ForcePageReset()
	ElseIf a_option == hideAllOption
		Tracker.ShowAllRegions(False)
		ForcePageReset()
	ElseIf a_option == automaticOption
		Tracker.ForgetChoices()
		ForcePageReset()
	Else
		Int region = regionOptions.Find(a_option)
		If region >= 0
			Tracker.ShowRegion(region, !Tracker.IsRegionShown(region))
			SetToggleOptionValue(a_option, Tracker.IsRegionShown(region))
		EndIf
	EndIf
EndEvent

; The region boxes have no default of their own: "Forget my choices" resets them together.
Event OnOptionDefault(Int a_option)
	If CurrentPage == "$WQM_PageStones"
		Return
	EndIf

	If a_option == questModeOption && !Tracker.QuestsShown()
		OnOptionSelect(a_option)
	ElseIf a_option == autoUnlockOption && !Tracker.UnlocksOnFirstFind()
		OnOptionSelect(a_option)
	EndIf
EndEvent
