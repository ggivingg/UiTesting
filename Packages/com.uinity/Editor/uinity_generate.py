#!/usr/bin/env python3
"""Deterministic uiNity configuration-to-UI Toolkit artifact generator."""
import argparse
import hashlib
import json
import re
import sys
from pathlib import Path

GENERATOR_VERSION = "0.7.0"
EXPECTED = [("start", "start_game"), ("settings", "open_settings"), ("quit", "quit_game")]
PAUSE_EXPECTED = [("resume", "resume_game"), ("settings", "open_settings"),
                  ("main-menu", "return_to_main_menu"), ("quit", "quit_game")]
SAVE_MAIN_EXPECTED = [("continue", "continue_game"), ("load", "load_game")]
SAVE_PAUSE_EXPECTED = [("save", "save_game"), ("load", "load_game")]


def fail(message):
    raise ValueError(message)


def validate(config):
    if config.get("schema_version") != "0.1.0":
        fail("schema_version must be \"0.1.0\".")
    game = config.get("game")
    if not isinstance(game, dict) or not isinstance(game.get("title"), str) or not game["title"].strip():
        fail("game.title is required and must be a non-empty string.")
    theme = config.get("theme")
    if not isinstance(theme, dict):
        fail("theme is required and must contain background, primary, and text colors.")
    for key in ("background", "primary", "text"):
        if not isinstance(theme.get(key), str) or not re.fullmatch(r"#[0-9A-Fa-f]{6}", theme[key]):
            fail(f"theme.{key} must be a six-digit hex color such as #171C28.")
    menu = config.get("main_menu")
    if not isinstance(menu, dict) or menu.get("enabled") is not True:
        fail("main_menu.enabled must be true.")
    buttons = menu.get("buttons")
    if not isinstance(buttons, list):
        fail("main_menu.buttons must be a list containing start, settings, and quit.")
    save_load = config.get("save_load")
    save_enabled = save_load is not None
    if save_enabled:
        if not isinstance(save_load, dict) or save_load.get("enabled") is not True:
            fail("save_load.enabled must be true when save_load is present.")
        if save_load.get("slots", 3) != 3:
            fail("save_load.slots must be 3 in uiNity 0.3.0.")
    main_expected = EXPECTED + SAVE_MAIN_EXPECTED if save_enabled else EXPECTED
    by_id = {}
    for i, button in enumerate(buttons):
        if not isinstance(button, dict):
            fail(f"main_menu.buttons[{i}] must be an object.")
        identifier, label, action = button.get("id"), button.get("label"), button.get("action")
        if identifier not in {key for key, _ in main_expected}:
            allowed = ", ".join(key for key, _ in main_expected)
            fail(f"main_menu.buttons[{i}].id must be one of {allowed}.")
        if identifier in by_id:
            fail(f"Duplicate button id '{identifier}'.")
        if action != dict(main_expected)[identifier]:
            fail(f"Button '{identifier}' action must be '{dict(main_expected)[identifier]}'.")
        if not isinstance(label, str) or not label.strip():
            fail(f"Button '{identifier}' label must be a non-empty string.")
        by_id[identifier] = button
    missing = [key for key, _ in main_expected if key not in by_id]
    if missing:
        fail("Missing required main_menu button(s): " + ", ".join(missing) + ".")
    pause = config.get("pause_menu")
    pause_by_id = {}
    if save_enabled and pause is None:
        fail("pause_menu is required when save_load is enabled so Save/Load are reachable while paused.")
    if pause is not None:
        if not isinstance(pause, dict) or pause.get("enabled") is not True:
            fail("pause_menu.enabled must be true when pause_menu is present.")
        pause_buttons = pause.get("buttons")
        if not isinstance(pause_buttons, list):
            fail("pause_menu.buttons must be a list containing resume, settings, main-menu, and quit.")
        pause_expected = PAUSE_EXPECTED + SAVE_PAUSE_EXPECTED if save_enabled else PAUSE_EXPECTED
        expected_actions = dict(pause_expected)
        for i, button in enumerate(pause_buttons):
            if not isinstance(button, dict):
                fail(f"pause_menu.buttons[{i}] must be an object.")
            identifier, label, action = button.get("id"), button.get("label"), button.get("action")
            if identifier not in expected_actions:
                allowed = ", ".join(key for key, _ in pause_expected)
                fail(f"pause_menu.buttons[{i}].id must be one of {allowed}.")
            if identifier in pause_by_id:
                fail(f"Duplicate pause button id '{identifier}'.")
            if action != expected_actions[identifier]:
                fail(f"Pause button '{identifier}' action must be '{expected_actions[identifier]}'.")
            if not isinstance(label, str) or not label.strip():
                fail(f"Pause button '{identifier}' label must be a non-empty string.")
            pause_by_id[identifier] = button
        missing = [key for key, _ in pause_expected if key not in pause_by_id]
        if missing:
            fail("Missing required pause_menu button(s): " + ", ".join(missing) + ".")
    hud = config.get("gameplay_hud")
    if hud is not None:
        if not isinstance(hud, dict) or hud.get("enabled") is not True:
            fail("gameplay_hud.enabled must be true when gameplay_hud is present.")
        components = hud.get("components")
        supported = ("health", "resource", "counter", "objective", "context_prompt")
        if not isinstance(components, dict):
            fail("gameplay_hud.components must define independently configurable components.")
        for component in supported:
            item = components.get(component)
            if not isinstance(item, dict) or not isinstance(item.get("enabled"), bool):
                fail(f"gameplay_hud.components.{component}.enabled must be a boolean.")
            if "label" in item and not isinstance(item["label"], str):
                fail(f"gameplay_hud.components.{component}.label must be a string.")
            if "value" in item and not isinstance(item["value"], (str, int, float)):
                fail(f"gameplay_hud.components.{component}.value must be a string or number.")
            if "style" in item and not isinstance(item["style"], dict):
                fail(f"gameplay_hud.components.{component}.style must be an object.")
        if "style" in hud and not isinstance(hud["style"], dict):
            fail("gameplay_hud.style must be an object.")
    settings = config.get("settings_foundation")
    if settings is not None:
        if not isinstance(settings, dict) or settings.get("enabled") is not True:
            fail("settings_foundation.enabled must be true when settings_foundation is present.")
        if settings.get("schema_version") != 1:
            fail("settings_foundation.schema_version must be 1 in uiNity 0.6.0.")
    audio = config.get("audio_settings")
    if audio is not None:
        if not isinstance(audio, dict) or audio.get("enabled") is not True:
            fail("audio_settings.enabled must be true when audio_settings is present.")
        if settings is None or settings.get("enabled") is not True:
            fail("audio_settings requires settings_foundation.enabled to be true.")
        if audio.get("schema_version") != 1:
            fail("audio_settings.schema_version must be 1 in uiNity 0.6.0.")
        if not isinstance(audio.get("category", "Audio"), str) or not audio.get("category", "Audio").strip():
            fail("audio_settings.category must be a non-empty string.")
        for key in ("music_enabled", "sound_effects_enabled", "master_muted_default"):
            if key in audio and not isinstance(audio[key], bool):
                fail(f"audio_settings.{key} must be a boolean.")
        for key in ("master_default", "music_default", "sound_effects_default"):
            value = audio.get(key, 100)
            if isinstance(value, bool) or not isinstance(value, (int, float)) or not 0 <= value <= 100:
                fail(f"audio_settings.{key} must be a number from 0 to 100.")
    display = config.get("display_settings")
    if display is not None:
        if not isinstance(display, dict) or display.get("enabled") is not True:
            fail("display_settings.enabled must be true when display_settings is present.")
        if settings is None or settings.get("enabled") is not True:
            fail("display_settings requires settings_foundation.enabled to be true.")
        if display.get("schema_version") != 1:
            fail("display_settings.schema_version must be 1 in uiNity 0.7.0.")
        if display.get("category", "Display") != "Display":
            fail("display_settings.category must be Display.")
        if display.get("confirmation_seconds", 15) != 15:
            fail("display_settings.confirmation_seconds must be 15.")
    return by_id, pause_by_id


def xml_escape(value):
    return value.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;").replace('"', "&quot;").replace("'", "&apos;")


def generate(config, buttons, pause_buttons):
    title = xml_escape(config["game"]["title"])
    save_enabled = (config.get("save_load") or {}).get("enabled", False)
    main_expected = EXPECTED + SAVE_MAIN_EXPECTED if save_enabled else EXPECTED
    main_output_order = ([EXPECTED[0]] + SAVE_MAIN_EXPECTED + EXPECTED[1:]) if save_enabled else main_expected
    button_xml = "\n".join(f'        <ui:Button name="{key}" text="{xml_escape(buttons[key]["label"])}" class="menu-button" />' for key, _ in main_output_order)
    uxml = f'''<?xml version="1.0" encoding="utf-8"?>
<ui:UXML xmlns:ui="UnityEngine.UIElements" xmlns:uie="UnityEditor.UIElements">
    <ui:Style src="main-menu.uss" />
    <ui:VisualElement name="screen" class="screen">
      <ui:VisualElement class="menu-card">
        <ui:Label name="game-title" text="{title}" class="game-title" />
        {'<ui:Label name="menu-status" text="" class="menu-status" />' if save_enabled else ''}
        <ui:VisualElement class="menu-actions">
{button_xml}
        </ui:VisualElement>
      </ui:VisualElement>
    </ui:VisualElement>
</ui:UXML>
'''
    theme = config["theme"]
    uss = f'''/* Generated by uiNity {GENERATOR_VERSION}; customize a copy outside Generated to preserve edits. */
.screen {{ flex-grow: 1; justify-content: center; align-items: center; background-color: {theme["background"]}; }}
.menu-card {{ width: 480px; max-width: 92%; max-height: 92%; padding: 36px; align-items: center; background-color: #222A3A; border-radius: 16px; }}
.game-title {{ color: {theme["text"]}; font-size: 36px; -unity-font-style: bold; margin-bottom: 28px; -unity-text-align: middle-center; }}
.menu-status {{ min-height: 24px; margin-bottom: 4px; color: {theme["text"]}; -unity-text-align: middle-center; }}
.menu-status.error {{ color: #FF9B91; }}
.menu-actions {{ width: 100%; }}
.menu-button {{ height: 60px; margin-bottom: 12px; color: {theme["text"]}; background-color: #303A4D; border-width: 3px; border-color: #303A4D; border-radius: 8px; font-size: 20px; -unity-font-style: bold; }}
.menu-button:hover {{ background-color: {theme["primary"]}; border-color: {theme["primary"]}; color: {theme["background"]}; }}
.menu-button:focus {{ background-color: {theme["primary"]}; border-color: #FFFFFF; color: {theme["background"]}; }}
.menu-button:active {{ background-color: #B87C45; }}
@media (max-width: 700px) {{ .menu-card {{ width: 92%; padding: 24px; }} .game-title {{ font-size: 30px; }} .menu-button {{ height: 58px; font-size: 19px; }} }}
'''
    artifacts = {"MainMenu.uxml": uxml, "main-menu.uss": uss}
    settings_foundation = config.get("settings_foundation")
    if settings_foundation and settings_foundation.get("enabled"):
        artifacts["Settings.uxml"] = '''<?xml version="1.0" encoding="utf-8"?>
<ui:UXML xmlns:ui="UnityEngine.UIElements">
    <ui:Style src="settings.uss" />
    <ui:VisualElement name="settings-screen" class="settings-screen">
      <ui:VisualElement class="settings-card">
        <ui:VisualElement class="settings-header">
          <ui:Label text="Settings" class="settings-title" />
          <ui:Label name="settings-version" text="" class="settings-version" />
        </ui:VisualElement>
        <ui:Label name="settings-status" text="" class="settings-status" />
        <ui:ScrollView name="settings-categories" class="settings-categories" />
        <ui:VisualElement class="settings-actions">
          <ui:Button name="back" text="Back" class="settings-secondary" />
          <ui:Button name="settings-defaults" text="Restore Defaults" class="settings-secondary" />
          <ui:Button name="settings-cancel" text="Cancel" class="settings-secondary" />
          <ui:Button name="settings-apply" text="Apply" class="settings-primary" />
        </ui:VisualElement>
      </ui:VisualElement>
    </ui:VisualElement>
</ui:UXML>
'''
        artifacts["settings.uss"] = f'''/* Generated by uiNity {GENERATOR_VERSION}; setting definitions are registered by the consuming game. */
.settings-screen {{ flex-grow: 1; justify-content: center; align-items: center; background-color: {theme["background"]}; }}
.settings-card {{ width: 900px; max-width: 94%; max-height: 94%; padding: 28px 34px; background-color: #222A3A; border-radius: 14px; }}
.settings-header {{ flex-direction: row; align-items: baseline; justify-content: space-between; }}
.settings-title {{ color: {theme["text"]}; font-size: 32px; -unity-font-style: bold; }}
.settings-version {{ color: #AEBAC8; font-size: 13px; }}
.settings-status {{ min-height: 22px; margin-top: 4px; margin-bottom: 6px; color: #AEBAC8; font-size: 13px; }}
.settings-status.error {{ color: #FF9B91; }}
.settings-categories {{ flex-grow: 1; flex-shrink: 1; min-height: 100px; }}
.settings-category {{ margin-top: 8px; margin-bottom: 10px; padding: 12px 16px; background-color: #293244; border-radius: 8px; }}
.settings-category-header {{ flex-direction: row; align-items: center; margin-bottom: 7px; }}
.settings-category-title {{ flex-grow: 1; color: {theme["primary"]}; font-size: 17px; -unity-font-style: bold; }}
.settings-category-restore {{ height: 32px; min-width: 176px; color: #AEBAC8; background-color: #303A4D; border-radius: 5px; font-size: 12px; }}
.settings-category-restore:hover, .settings-category-restore:focus {{ background-color: {theme["primary"]}; color: {theme["background"]}; border-color: #FFFFFF; }}
.setting-row {{ min-height: 68px; flex-direction: row; align-items: center; padding: 8px 4px; border-top-width: 1px; border-top-color: #3A4556; }}
.setting-heading {{ flex-grow: 1; margin-right: 18px; }}
.setting-label {{ color: {theme["text"]}; font-size: 16px; -unity-font-style: bold; }}
.setting-description {{ margin-top: 3px; color: #AEBAC8; font-size: 12px; white-space: normal; }}
.setting-toggle {{ min-width: 90px; }} .setting-slider {{ width: 270px; }}
.setting-number-value {{ width: 72px; margin-left: 12px; color: {theme["text"]}; -unity-text-align: middle-right; }}
.setting-dropdown {{ min-width: 220px; }} .setting-readonly {{ min-width: 140px; color: #AEBAC8; -unity-text-align: middle-right; }}
.settings-actions {{ flex-direction: row; justify-content: flex-end; align-items: center; margin-top: 10px; }}
.settings-actions Button {{ min-width: 122px; height: 46px; margin-left: 8px; color: {theme["text"]}; background-color: #303A4D; border-radius: 6px; font-size: 15px; }}
.settings-actions Button:hover, .settings-actions Button:focus {{ background-color: {theme["primary"]}; color: {theme["background"]}; border-color: #FFFFFF; }}
.settings-primary {{ -unity-font-style: bold; }} .settings-actions Button:disabled {{ opacity: 0.45; }}
.display-confirmation-overlay {{ position: absolute; left: 0; right: 0; top: 0; bottom: 0; justify-content: center; align-items: center; background-color: rgba(8, 12, 19, 0.88); }}
.display-confirmation-card {{ width: 480px; max-width: 90%; padding: 28px; align-items: center; background-color: #222A3A; border-width: 2px; border-color: {theme["primary"]}; border-radius: 12px; }}
.display-confirmation-card Label {{ margin-bottom: 12px; color: {theme["text"]}; -unity-text-align: middle-center; white-space: normal; }}
.display-confirmation-actions {{ width: 100%; flex-direction: row; justify-content: center; margin-top: 12px; }}
.display-confirmation-actions Button {{ min-width: 150px; height: 48px; margin: 0 6px; color: {theme["text"]}; background-color: #303A4D; border-radius: 6px; }}
.display-confirmation-actions Button:hover, .display-confirmation-actions Button:focus {{ color: {theme["background"]}; background-color: {theme["primary"]}; border-color: #FFFFFF; }}
@media (max-width: 700px) {{ .settings-card {{ width: 96%; padding: 18px; }} .settings-title {{ font-size: 27px; }} .setting-slider {{ width: 170px; }} .setting-row {{ min-height: 62px; }} .settings-actions {{ flex-wrap: wrap; }} .settings-actions Button {{ min-width: 100px; }} }}
'''
    audio = config.get("audio_settings")
    if audio and audio.get("enabled"):
        audio_config = {
            "schemaVersion": audio.get("schema_version", 1),
            "category": audio.get("category", "Audio"),
            "musicEnabled": audio.get("music_enabled", True),
            "soundEffectsEnabled": audio.get("sound_effects_enabled", True),
            "masterDefault": audio.get("master_default", 100),
            "musicDefault": audio.get("music_default", 100),
            "soundEffectsDefault": audio.get("sound_effects_default", 100),
            "masterMutedDefault": audio.get("master_muted_default", False),
        }
        artifacts["audio-settings-config.json"] = json.dumps(audio_config, indent=2, sort_keys=True) + "\n"
    display = config.get("display_settings")
    if display and display.get("enabled"):
        display_config = {"schemaVersion": 1, "category": "Display", "confirmationSeconds": 15}
        artifacts["display-settings-config.json"] = json.dumps(display_config, indent=2, sort_keys=True) + "\n"
    hud = config.get("gameplay_hud")
    if hud and hud.get("enabled"):
        components = hud["components"]
        entries = []
        styles = []
        for key, default_label, default_value in (
            ("health", "Health", "100 / 100"), ("resource", "Energy", "100 / 100"),
            ("counter", "Items", "0"), ("objective", "Objective", "Explore the area"),
            ("context_prompt", "", "")):
            item = components[key]
            if not item["enabled"]:
                continue
            label = xml_escape(str(item.get("label", default_label)))
            value = xml_escape(str(item.get("value", default_value)))
            style = item.get("style", {})
            style_class = re.sub(r"[^a-z0-9_-]", "-", str(style.get("class", "" )).lower()).strip("-")
            extra_class = f" {xml_escape(style_class)}" if style_class else ""
            if key in ("health", "resource"):
                entries.append(f'''        <ui:VisualElement name="{key}-component" class="hud-card {key}-card{extra_class}">
            <ui:Label name="{key}-label" text="{label}" class="hud-label" />
            <ui:Label name="{key}-value" text="{value}" class="hud-value" />
            <ui:VisualElement class="hud-track"><ui:VisualElement name="{key}-fill" class="hud-fill {key}-fill" /></ui:VisualElement>
        </ui:VisualElement>''')
            elif key == "counter":
                entries.append(f'''        <ui:VisualElement name="counter-component" class="hud-card counter-card{extra_class}">
            <ui:Label name="counter-label" text="{label}" class="hud-label" />
            <ui:Label name="counter-value" text="{value}" class="hud-value counter-value" />
        </ui:VisualElement>''')
            elif key == "objective":
                entries.append(f'''        <ui:VisualElement name="objective-component" class="hud-card objective-card{extra_class}">
            <ui:Label text="{label}" class="hud-eyebrow" />
            <ui:Label name="objective-text" text="{value}" class="objective-text" />
        </ui:VisualElement>''')
            else:
                entries.append(f'''        <ui:VisualElement name="context-component" class="context-card{extra_class}">
            <ui:Label name="context-text" text="{value}" class="context-text" />
        </ui:VisualElement>''')
        artifacts["GameplayHud.uxml"] = f'''<?xml version="1.0" encoding="utf-8"?>
<ui:UXML xmlns:ui="UnityEngine.UIElements">
    <ui:Style src="gameplay-hud.uss" />
    <ui:VisualElement name="hud-layout" class="hud-layout">
{chr(10).join(entries)}
    </ui:VisualElement>
</ui:UXML>
'''
        hud_style = hud.get("style", {})
        hud_primary = hud_style.get("primary", theme["primary"])
        if not isinstance(hud_primary, str) or not re.fullmatch(r"#[0-9A-Fa-f]{6}", hud_primary):
            fail("gameplay_hud.style.primary must be a six-digit hex color such as #D59B62.")
        artifacts["gameplay-hud.uss"] = f'''/* Generated by uiNity {GENERATOR_VERSION}; component values and visibility are adapter-driven. */
.hud-layout {{ position: absolute; left: 28px; right: 28px; top: 24px; bottom: 22px; justify-content: space-between; align-items: flex-start; -unity-picking-mode: ignore; }}
.hud-card {{ padding: 14px 18px; margin-bottom: 10px; background-color: rgba(17, 24, 35, 0.90); border-left-width: 3px; border-left-color: {hud_primary}; border-radius: 7px; }}
.health-card, .resource-card {{ width: 268px; }}
.health-card {{ border-left-color: #E77D70; }} .resource-card {{ border-left-color: #73BFC3; }}
.hud-label, .hud-eyebrow {{ color: #AEBAC8; font-size: 12px; -unity-font-style: bold; letter-spacing: 1px; }}
.hud-value {{ color: #F4F1E9; font-size: 20px; -unity-font-style: bold; margin-top: 2px; }}
.hud-track {{ height: 7px; margin-top: 9px; background-color: #34404E; border-radius: 4px; }}
.hud-fill {{ height: 100%; border-radius: 4px; }} .health-fill {{ background-color: #E77D70; }} .resource-fill {{ background-color: #73BFC3; }}
.counter-card {{ min-width: 150px; align-items: center; }} .counter-value {{ color: {hud_primary}; font-size: 26px; }}
.objective-card {{ position: absolute; top: 0; left: 50%; translate: -50% 0; width: 390px; max-width: 48%; align-items: center; text-align: center; }}
.objective-text {{ color: #F4F1E9; font-size: 16px; margin-top: 4px; white-space: normal; -unity-text-align: middle-center; }}
.context-card {{ position: absolute; left: 50%; bottom: 8px; translate: -50% 0; padding: 12px 20px; background-color: rgba(17, 24, 35, 0.94); border-width: 1px; border-color: rgba(213, 155, 98, 0.8); border-radius: 7px; }}
.context-text {{ color: #F4F1E9; font-size: 16px; -unity-font-style: bold; -unity-text-align: middle-center; }}
@media (max-width: 900px) {{ .hud-layout {{ left: 16px; right: 16px; top: 14px; bottom: 14px; }} .health-card, .resource-card {{ width: 220px; }} .objective-card {{ width: 310px; }} }}
'''
        artifacts["gameplay-hud-config.json"] = json.dumps(hud, indent=2, sort_keys=True) + "\n"
    if pause_buttons:
        pause_expected = PAUSE_EXPECTED + SAVE_PAUSE_EXPECTED if save_enabled else PAUSE_EXPECTED
        pause_output_order = ([PAUSE_EXPECTED[0]] + SAVE_PAUSE_EXPECTED + PAUSE_EXPECTED[1:]) if save_enabled else pause_expected
        pause_xml = "\n".join(
            f'        <ui:Button name="{key}" text="{xml_escape(pause_buttons[key]["label"])}" class="menu-button" />'
            for key, _ in pause_output_order)
        artifacts["PauseMenu.uxml"] = f'''<?xml version="1.0" encoding="utf-8"?>
<ui:UXML xmlns:ui="UnityEngine.UIElements" xmlns:uie="UnityEditor.UIElements">
    <ui:Style src="pause-menu.uss" />
    <ui:VisualElement name="screen" class="screen">
      <ui:VisualElement class="menu-card">
        <ui:Label name="screen-title" text="Paused" class="game-title" />
        <ui:VisualElement class="menu-actions">
{pause_xml}
        </ui:VisualElement>
      </ui:VisualElement>
    </ui:VisualElement>
</ui:UXML>
'''
        artifacts["pause-menu.uss"] = uss.replace(
            "/* Generated by uiNity", "/* Pause Menu generated by uiNity")
    if save_enabled:
        shared_style = "save-load.uss"
        slot_template = f'''<?xml version="1.0" encoding="utf-8"?>
<ui:UXML xmlns:ui="UnityEngine.UIElements">
    <ui:Style src="main-menu.uss" />
    <ui:Style src="{shared_style}" />
    <ui:VisualElement name="save-slot" class="save-slot">
        <ui:Label name="slot-title" text="Save Slot" class="slot-title" />
        <ui:Label name="slot-metadata" text="Empty slot" class="slot-metadata" />
        <ui:Button name="save-slot-select" text="Select" class="menu-button slot-button" />
    </ui:VisualElement>
</ui:UXML>
'''
        def save_screen(title_text, action):
            return f'''<?xml version="1.0" encoding="utf-8"?>
<ui:UXML xmlns:ui="UnityEngine.UIElements">
    <ui:Style src="main-menu.uss" />
    <ui:Style src="{shared_style}" />
    <ui:VisualElement name="screen" class="screen save-screen">
      <ui:VisualElement class="menu-card save-card">
        <ui:Label name="screen-title" text="{title_text}" class="game-title" />
        <ui:Label name="save-status" text="" class="save-status" />
        <ui:VisualElement name="save-slots" class="save-slots" />
        <ui:Button name="back" text="Back" class="menu-button" />
      </ui:VisualElement>
      <ui:VisualElement name="overwrite-host" class="overwrite-host" />
    </ui:VisualElement>
</ui:UXML>
'''
        confirmation = f'''<?xml version="1.0" encoding="utf-8"?>
<ui:UXML xmlns:ui="UnityEngine.UIElements">
    <ui:Style src="main-menu.uss" />
    <ui:Style src="{shared_style}" />
    <ui:VisualElement name="overwrite-dialog" class="confirm-card">
        <ui:Label name="confirmation-title" text="Overwrite save?" class="game-title" />
        <ui:Label name="confirmation-copy" text="This will replace the existing save in this slot." class="slot-metadata" />
        <ui:Button name="overwrite-confirm" text="Overwrite Save" class="menu-button" />
        <ui:Button name="overwrite-cancel" text="Cancel" class="menu-button" />
    </ui:VisualElement>
</ui:UXML>
'''
        save_style = f'''/* Generated by uiNity {GENERATOR_VERSION}; customize a copy outside Generated to preserve edits. */
.save-screen {{ position: relative; }}
.overwrite-host {{ position: absolute; left: 0; right: 0; top: 0; bottom: 0; display: none; justify-content: center; align-items: center; background-color: rgba(10, 13, 20, 0.82); }}
.overwrite-host.visible {{ display: flex; }}
.save-card {{ width: 720px; max-height: 96%; }}
.save-status {{ min-height: 24px; width: 100%; margin-bottom: 8px; color: {theme["text"]}; -unity-text-align: middle-center; }}
.save-status.error {{ color: #FF9B91; }}
.save-slots {{ width: 100%; flex-shrink: 1; }}
.save-slot {{ width: 100%; flex-direction: row; align-items: center; margin-bottom: 10px; padding: 10px; background-color: #303A4D; border-radius: 8px; }}
.slot-title {{ flex-grow: 1; color: {theme["text"]}; font-size: 18px; -unity-font-style: bold; }}
.slot-metadata {{ color: {theme["text"]}; font-size: 14px; white-space: normal; }}
.slot-button {{ width: 210px; height: 52px; margin: 0; }}
.menu-button:disabled {{ opacity: 0.45; }}
.confirm-card {{ width: 520px; max-width: 92%; padding: 28px; align-items: center; background-color: #222A3A; border-radius: 16px; }}
.confirm-card .game-title {{ margin-bottom: 12px; }}
.confirm-card .slot-metadata {{ margin-bottom: 16px; -unity-text-align: middle-center; }}
@media (max-width: 700px) {{ .save-card {{ width: 94%; padding: 18px; }} .save-slot {{ padding: 7px; }} .slot-button {{ width: 150px; font-size: 16px; }} .slot-title {{ font-size: 16px; }} .slot-metadata {{ font-size: 12px; }} }}
'''
        artifacts.update({
            "SaveGame.uxml": save_screen("Save Game", "save"),
            "LoadGame.uxml": save_screen("Load Game", "load"),
            "SaveSlot.uxml": slot_template,
            "OverwriteConfirmation.uxml": confirmation,
            shared_style: save_style,
        })
    return artifacts


def main():
    parser = argparse.ArgumentParser(description="Generate Unity UI Toolkit assets from uiNity JSON configuration.")
    parser.add_argument("--config", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()
    try:
        raw = args.config.read_bytes()
        config = json.loads(raw)
        buttons, pause_buttons = validate(config)
        artifacts = generate(config, buttons, pause_buttons)
        args.output.mkdir(parents=True, exist_ok=True)
        changed = []
        hashes = {}
        for name, content in sorted(artifacts.items()):
            encoded = content.encode("utf-8")
            target = args.output / name
            if not target.exists() or target.read_bytes() != encoded:
                target.write_bytes(encoded)
                changed.append(name)
            hashes[name] = hashlib.sha256(encoded).hexdigest()
        manifest_path = args.output / "generation-manifest.json"
        manifest = {
            "generator_version": GENERATOR_VERSION,
            "unity_editor_version": "6000.6.5f1",
            "input": {"path": args.config.as_posix(), "sha256": hashlib.sha256(raw).hexdigest()},
            "artifacts": hashes,
        }
        manifest_bytes = (json.dumps(manifest, indent=2, sort_keys=True) + "\n").encode("utf-8")
        if not manifest_path.exists() or manifest_path.read_bytes() != manifest_bytes:
            manifest_path.write_bytes(manifest_bytes)
            changed.append("generation-manifest.json")
        print(json.dumps({"status": "ok", "changed": changed, "output": str(args.output)}, sort_keys=True))
        return 0
    except (OSError, json.JSONDecodeError, ValueError) as exc:
        print(f"uinity generate: {exc}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
