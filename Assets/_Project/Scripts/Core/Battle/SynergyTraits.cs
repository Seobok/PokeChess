using System;
using System.Collections.Generic;
using System.Linq;
namespace PokeChess.Core.Battle {
// v0.9 workbook: evolution families and unit assignments. Original Pokemon types remain separate.
public static class SynergyTraits {
public const string Flame = "flame";
public const string Torrent = "torrent";
public const string Storm = "storm";
public const string Earth = "earth";
public const string Nature = "nature";
public const string Venom = "venom";
public const string Mystic = "mystic";
public const string Adversity = "adversity";
public const string Guardian = "guardian";
public const string Bruiser = "bruiser";
public const string Duelist = "duelist";
public const string Tracker = "tracker";
public const string Sorcerer = "sorcerer";
public const string Invoker = "invoker";
public const string Disruptor = "disruptor";
public const string Assassin = "assassin";
public const string Supporter = "supporter";
public static IReadOnlyList<string> Origins { get; } = Array.AsReadOnly(new[] { Flame, Torrent, Storm, Earth, Nature, Venom, Mystic, Adversity });
public static IReadOnlyList<string> CombatTraits { get; } = Array.AsReadOnly(new[] { Guardian, Bruiser, Duelist, Tracker, Sorcerer, Invoker, Disruptor, Assassin, Supporter });
public static IReadOnlyList<string> All { get; } = Array.AsReadOnly(Origins.Concat(CombatTraits).ToArray());
private static readonly Dictionary<string,(string family,string origin,string trait,int dex)> units = new Dictionary<string,(string,string,string,int)>(StringComparer.Ordinal) {
{ "caterpie", ("F01", Mystic, Disruptor, 10) },
{ "metapod", ("F01", Mystic, Disruptor, 11) },
{ "butterfree", ("F01", Mystic, Disruptor, 12) },
{ "weedle", ("F02", Venom, Duelist, 13) },
{ "kakuna", ("F02", Venom, Duelist, 14) },
{ "beedrill", ("F02", Venom, Duelist, 15) },
{ "pidgey", ("F03", Storm, Tracker, 16) },
{ "pidgeotto", ("F03", Storm, Tracker, 17) },
{ "pidgeot", ("F03", Storm, Tracker, 18) },
{ "ekans", ("F04", Venom, Disruptor, 23) },
{ "arbok", ("F04", Venom, Disruptor, 24) },
{ "sandshrew", ("F05", Earth, Bruiser, 27) },
{ "sandslash", ("F05", Earth, Bruiser, 28) },
{ "paras", ("F06", Venom, Disruptor, 46) },
{ "parasect", ("F06", Venom, Disruptor, 47) },
{ "diglett", ("F07", Earth, Assassin, 50) },
{ "dugtrio", ("F07", Earth, Assassin, 51) },
{ "psyduck", ("F08", Torrent, Invoker, 54) },
{ "golduck", ("F08", Torrent, Invoker, 55) },
{ "mankey", ("F09", Adversity, Duelist, 56) },
{ "primeape", ("F09", Adversity, Duelist, 57) },
{ "tentacool", ("F10", Torrent, Disruptor, 72) },
{ "tentacruel", ("F10", Torrent, Disruptor, 73) },
{ "farfetchd", ("F11", Adversity, Duelist, 83) },
{ "onix", ("F12", Earth, Guardian, 95) },
{ "voltorb", ("F13", Flame, Bruiser, 100) },
{ "electrode", ("F13", Flame, Bruiser, 101) },
{ "pikachu", ("F14", Storm, Sorcerer, 25) },
{ "raichu", ("F14", Storm, Sorcerer, 26) },
{ "clefairy", ("F15", Mystic, Supporter, 35) },
{ "clefable", ("F15", Mystic, Supporter, 36) },
{ "jigglypuff", ("F16", Nature, Supporter, 39) },
{ "wigglytuff", ("F16", Nature, Supporter, 40) },
{ "oddish", ("F17", Nature, Sorcerer, 43) },
{ "gloom", ("F17", Nature, Sorcerer, 44) },
{ "vileplume", ("F17", Nature, Sorcerer, 45) },
{ "meowth", ("F18", Adversity, Assassin, 52) },
{ "persian", ("F18", Adversity, Assassin, 53) },
{ "ponyta", ("F19", Flame, Bruiser, 77) },
{ "rapidash", ("F19", Flame, Bruiser, 78) },
{ "magnemite", ("F20", Storm, Invoker, 81) },
{ "magneton", ("F20", Storm, Invoker, 82) },
{ "doduo", ("F21", Storm, Tracker, 84) },
{ "dodrio", ("F21", Storm, Tracker, 85) },
{ "shellder", ("F22", Torrent, Guardian, 90) },
{ "cloyster", ("F22", Torrent, Guardian, 91) },
{ "cubone", ("F23", Earth, Tracker, 104) },
{ "marowak", ("F23", Earth, Tracker, 105) },
{ "koffing", ("F24", Venom, Sorcerer, 109) },
{ "weezing", ("F24", Venom, Sorcerer, 110) },
{ "tangela", ("F25", Nature, Supporter, 114) },
{ "horsea", ("F26", Torrent, Sorcerer, 116) },
{ "seadra", ("F26", Torrent, Sorcerer, 117) },
{ "bulbasaur", ("F27", Nature, Invoker, 1) },
{ "ivysaur", ("F27", Nature, Invoker, 2) },
{ "venusaur", ("F27", Nature, Invoker, 3) },
{ "charmander", ("F28", Flame, Sorcerer, 4) },
{ "charmeleon", ("F28", Flame, Sorcerer, 5) },
{ "charizard", ("F28", Flame, Sorcerer, 6) },
{ "squirtle", ("F29", Torrent, Guardian, 7) },
{ "wartortle", ("F29", Torrent, Guardian, 8) },
{ "blastoise", ("F29", Torrent, Guardian, 9) },
{ "poliwag", ("F30", Torrent, Bruiser, 60) },
{ "poliwhirl", ("F30", Torrent, Bruiser, 61) },
{ "poliwrath", ("F30", Torrent, Bruiser, 62) },
{ "slowpoke", ("F31", Torrent, Guardian, 79) },
{ "slowbro", ("F31", Torrent, Guardian, 80) },
{ "hitmonlee", ("F32", Adversity, Assassin, 106) },
{ "chansey", ("F33", Nature, Supporter, 113) },
{ "kangaskhan", ("F34", Adversity, Bruiser, 115) },
{ "mr-mime", ("F35", Mystic, Supporter, 122) },
{ "jynx", ("F36", Mystic, Disruptor, 124) },
{ "electabuzz", ("F37", Storm, Duelist, 125) },
{ "kabuto", ("F38", Earth, Assassin, 140) },
{ "kabutops", ("F38", Earth, Assassin, 141) },
{ "aerodactyl", ("F39", Storm, Tracker, 142) },
{ "nidoran-f", ("F40", Venom, Guardian, 29) },
{ "nidorina", ("F40", Venom, Guardian, 30) },
{ "nidoqueen", ("F40", Venom, Guardian, 31) },
{ "nidoran-m", ("F41", Venom, Duelist, 32) },
{ "nidorino", ("F41", Venom, Duelist, 33) },
{ "nidoking", ("F41", Venom, Duelist, 34) },
{ "growlithe", ("F42", Flame, Sorcerer, 58) },
{ "arcanine", ("F42", Flame, Sorcerer, 59) },
{ "abra", ("F43", Mystic, Invoker, 63) },
{ "kadabra", ("F43", Mystic, Invoker, 64) },
{ "alakazam", ("F43", Mystic, Invoker, 65) },
{ "machop", ("F44", Adversity, Bruiser, 66) },
{ "machoke", ("F44", Adversity, Bruiser, 67) },
{ "machamp", ("F44", Adversity, Bruiser, 68) },
{ "geodude", ("F45", Earth, Guardian, 74) },
{ "graveler", ("F45", Earth, Guardian, 75) },
{ "golem", ("F45", Earth, Guardian, 76) },
{ "gastly", ("F46", Venom, Disruptor, 92) },
{ "haunter", ("F46", Venom, Disruptor, 93) },
{ "gengar", ("F46", Venom, Disruptor, 94) },
{ "scyther", ("F47", Nature, Duelist, 123) },
{ "pinsir", ("F48", Nature, Duelist, 127) },
{ "dratini", ("F49", Adversity, Tracker, 147) },
{ "dragonair", ("F49", Adversity, Tracker, 148) },
{ "dragonite", ("F49", Adversity, Tracker, 149) },
{ "lapras", ("F50", Torrent, Disruptor, 131) },
{ "porygon", ("F51", Mystic, Invoker, 137) },
{ "snorlax", ("F52", Earth, Bruiser, 143) },
{ "articuno", ("F53", Storm, Disruptor, 144) },
{ "zapdos", ("F54", Storm, Invoker, 145) },
{ "moltres", ("F55", Flame, Sorcerer, 146) },
{ "mewtwo", ("F56", Mystic, Sorcerer, 150) },
{ "mew", ("F57", Nature, Supporter, 151) },
};
public static string Family(string id) => units.TryGetValue(id, out var u) ? u.family : id;
public static int Dex(string id) => units.TryGetValue(id, out var u) ? u.dex : int.MaxValue;
public static string[] ForPokemon(string id) => units.TryGetValue(id,out var u) ? new[] {u.origin,u.trait} : Array.Empty<string>();
public static string Name(string id) { switch(id) {
case Flame: return "화염";
case Torrent: return "격류";
case Storm: return "폭풍";
case Earth: return "대지";
case Nature: return "자연";
case Venom: return "맹독";
case Mystic: return "신비";
case Adversity: return "역경";
case Guardian: return "수호자";
case Bruiser: return "투사";
case Duelist: return "결투가";
case Tracker: return "추적자";
case Sorcerer: return "술사";
case Invoker: return "기원자";
case Disruptor: return "교란자";
case Assassin: return "암살자";
case Supporter: return "지원가";
default: return id; } }
public static int[] Thresholds(string id) { switch(id) {
case Flame: return new[] {2,3,5};
case Torrent: case Nature: return new[] {2,4,6,10};
case Guardian: return new[] {2,4,5};
case Tracker: return new[] {2,3,4};
case Assassin: return new[] {2,3};
case Invoker: case Supporter: return new[] {2,4};
default: return new[] {2,4,6}; } }
public static string Description(string id) { switch(id) {
case Flame: return "화염 유닛마다 처음 스킬 피해를 준 칸에 불길을 만듭니다.\n(2) 불길이 3초간 매초 특수 피해 25를 줍니다.\n(3) 불길 위에서 화상 상태의 적이 쓰러지면 인접한 한 칸으로 2초간 번집니다. 번진 불길은 다시 번지지 않습니다.\n(5) 불길이 주변 1칸까지 넓어지고, 생성 시 주변 적에게 특수 피해 60을 줍니다.";
case Torrent: return "전투 시작 4초 후부터 7초마다 밀물과 썰물이 번갈아 옵니다.\n밀물  전방의 적을 1칸 밀쳐냅니다.\n썰물  격류 아군에게 7초간 보호막 60을 부여합니다.\n(2) 밀물이 최대 2명을 밀쳐냅니다.\n(4) 밀물 대상이 3명으로 늘고, 격류 아군과 인접한 아군도 썰물 효과를 받습니다.\n(6) 밀물이 전방 2열에서 최대 5명에게 특수 피해 30을 줍니다. 썰물은 에너지 8도 회복합니다.\n(10) 전투 시작과 동시에 대해일이 발생합니다.\n\n대해일\n모든 적에게 특수 피해 4,500을 주고 2칸 밀쳐내며 1.5초간 기절시킵니다.\n이후 4초마다 밀물과 썰물이 교대합니다. 밀물은 모든 적에게 특수 피해 1,000을 주고 1칸 밀쳐냅니다.";
case Storm: return "폭풍 유닛이 스킬을 마치면 가장 가까운 적에게 낙뢰가 떨어집니다. 유닛마다 2초에 한 번 발동합니다.\n(2) 낙뢰가 특수 피해 80을 줍니다.\n(4) 최대 2명에게 더 튕기며 피해가 매번 30%씩 줄어듭니다. 연쇄를 포함해 발동 한 번에 팀 전하 1을 얻습니다.\n(6) 전하 4를 모으면 모두 소모해 모든 적에게 특수 피해 140을 주고 1초간 공격 속도를 30% 낮춥니다.\n\n회로\n전투 시작 시 서로 인접해 연결된 폭풍 유닛의 진화 계열이 2종이면 낙뢰 피해가 15%, 3종 이상이면 25% 증가합니다.";
case Earth: return "전투 시작 시 바위에 인접한 모든 아군이 강화됩니다. 이동해도 효과가 유지되며 이전 단계의 효과가 함께 적용됩니다.\n(2) 바위 1개를 생성하고 6초간 보호막 160을 부여합니다.\n(4) 바위가 2개로 늘고 최대 체력이 10% 증가합니다.\n(6) 받는 모든 피해가 10% 감소합니다.";
case Nature: return "전투 시작 시 자연의 수호자를 소환합니다. 에너지 100을 모으면 주변 1칸의 적을 도발하고 자신에게 3초간 보호막을 부여합니다. 속박은 2칸 안의 가까운 적부터 적용합니다.\n(2) 아라리  체력 700 · 보호막 120 · 도발 1.25초\n(4) 나시  체력 1,200 · 보호막 200 · 도발 1.25초. 가까운 적 최대 3명을 1.25초간 속박합니다.\n(6) 강화 나시  체력 2,050 · 보호막 300 · 도발 1.5초. 가까운 적 최대 4명을 1.5초간 속박합니다.\n(10) 수호자 대신 체력 15,000의 세계수 나시를 소환합니다.\n\n세계수 나시\n전투 시작  모든 적을 2초간 속박하고 자신에게 5초간 보호막 3,000을 부여합니다.\n맵 장악  5초마다 모든 적에게 특수 피해 6,000을 주고 2초간 속박합니다.\n심판  에너지 100을 모으면 주변 2칸의 적을 1.5초간 도발하고 모든 적에게 기본 특수 피해 1,500을 줍니다. 모든 아군이 잃은 체력의 30%를 회복합니다.";
case Venom: return "맹독 유닛의 기본 공격이나 스킬이 적중하면 5초간 오염시킵니다. 적마다 처음 직접 오염될 때 특수 피해 60을 받습니다.\n플레이어 전투에서 오염된 적이 쓰러지면 표본을 얻습니다. 소환수는 제외합니다.\n(2) 적 한 명당 표본 1개를 얻습니다.\n(4) 표본 2개를 얻고 주변 2칸 안의 오염되지 않은 적 1명에게 오염이 옮겨갑니다.\n(6) 표본 3개를 얻고 오염이 최대 2명에게 옮겨갑니다.\n\n맹독 연구\n표본 10 · 맹독 2  오염된 적의 에너지 획득량이 20% 감소합니다.\n표본 40 · 맹독 4  오염된 적이 스킬을 마치면 특수 피해 50을 받습니다. 적마다 5초에 한 번 발동합니다.\n표본 120 · 맹독 6  위 피해가 120으로 증가하고 주변 1칸의 적에게도 적용됩니다.\n연구는 전투 시작 시 결정됩니다. 소환수가 아닌 적을 오염시키고 표본을 얻지 못하면 표본 1개를 받습니다.";
case Mystic: return "신비가 활성화된 상태로 플레이어 전투에 참여하면 무료 상점 새로고침을 충전합니다. 사용 전까지 보관하며 사용 후 다시 충전합니다.\n(2) 전투 2회로 무료 새로고침 1회를 충전합니다.\n(4) 전투 1회만으로 충전합니다.\n(6) 무료 새로고침 전에 원하는 계열을 지정할 수 있습니다.\n\n예언\n무료 새로고침 시 첫 번째 칸의 코스트에 맞는 포켓몬이 있으면 지정한 계열을 우선 제시합니다.";
case Adversity: return "플레이어 전투에서 패배하면 투지가 쌓입니다. 역경이 활성화된 상태로 승리하면 투지를 모두 사용해 보상을 받습니다.\n(2) 패배 시 투지 +1\n(4) 패배 시 투지 +2\n(6) 패배 시 투지 +3. 승리하면 역경 유닛이 강화됩니다.\n\n연패 보너스\n3연패 +1   ·   5연패 +2   ·   7연패 +3   ·   9연패 이상 +4\n\n승리 보상\n투지 1부터 골드, 10부터 재료가 보상에 등장합니다.\n투지 18부터 세 가지 보상 중 하나를 선택합니다.\n역경을 끄고 승리하면 보상 없이 투지의 절반을 잃습니다.\n\n불굴의 의지 · 역경 6\n승리 시 투지에 따라 최대 체력, 공격력, 주문력이 증가합니다.\n10점 +5%   ·   18점 +10%   ·   30점 +15%   ·   45점 +20%\n가장 높은 보너스만 저장하며 역경 6일 때 적용됩니다.";
case Guardian: return "수호자의 방어력과 특수 방어력이 함께 증가합니다.\n전투 시작 시 수호자마다 현재 체력이 낮은 아군부터 한 명씩 보호합니다. 수호자와 소환수는 제외하며 중복 보호하지 않습니다.\n(2) 두 방어력 +10 · 보호 대상이 받는 피해 4% 감소\n(4) 두 방어력 +20 · 보호 대상이 받는 피해 7% 감소. 첫 피해는 추가로 15% 감소합니다.\n(5) 두 방어력 +28 · 보호 대상이 받는 피해 10% 감소. 첫 피해는 추가로 20% 감소합니다.\n\n최후의 보호 · 수호자 5\n보호 대상의 체력이 처음 50% 이하가 되면 5초간 대상 최대 체력의 12%만큼 보호막을 부여합니다.";
case Bruiser: return "모든 아군의 최대 체력이 증가합니다. 투사는 추가로 체력이 증가하며, 아래 투사 수치에는 아군 보너스가 포함됩니다.\n모든 아군|투사 합계\n(2) +4%|+14%\n(4) +6%|+28%\n(6) +8%|+46%\n\n끈질긴 생명력 · 투사 6\n각 투사의 체력이 처음 40% 이하가 되면 4초간 받는 피해가 15% 감소합니다. 전투당 한 번 발동합니다.";
case Duelist: return "결투가는 기본 공격이 적중할 때마다 공격 속도가 증가합니다. 최대 6회 중첩되며 전투가 끝날 때까지 유지됩니다.\n중첩당 공격 속도|최대 증가량\n(2) +4%|+24%\n(4) +6%|+36%\n(6) +8%|+48%\n\n추격 · 결투가 6\n적 처치에 관여하면 가장 가까운 적으로 대상을 바꾸고 2초간 이동 속도가 40% 증가합니다. 이때 다음 기본 공격이 공격력의 25%만큼 추가 피해를 줍니다.\n재사용 대기시간  결투가마다 5초";
case Tracker: return "추적자의 기본 공격과 피해 스킬이 적중하면 3초간 표식을 남깁니다. 아군 추적자가 표식을 공유하며 최대 3개까지 쌓입니다.\n추적자는 표식이 2개 이상인 적에게 더 큰 피해를 줍니다.\n(2) 피해량 +10%\n(3) 피해량 +18% · 표식이 3개가 되면 특수 피해 70\n(4) 피해량 +25% · 표식이 3개가 되면 특수 피해 110\n\n표식 발동 조건\n한 번의 스킬로 여러 번 맞혀도 적마다 표식 1개만 쌓입니다. 추가 피해는 표식이 2개에서 3개로 늘 때 적마다 5초에 한 번 발동합니다.\n\n표식 전이 · 추적자 4\n표식이 있는 적이 쓰러지면 그 위치에서 가장 가까운 적에게 표식 1개를 부여합니다.";
case Sorcerer: return "술사는 주문력이 증가합니다. 스킬 사용을 완료할 때마다 추가 주문력을 얻으며 전투가 끝날 때까지 유지됩니다.\n기본 증가량|스킬당 × 횟수|최대 합계\n(2) +12|+3 × 4회|+24\n(4) +24|+5 × 5회|+49\n(6) +36|+8 × 6회|+84";
case Invoker: return "전투 시작 후 3초마다 모든 아군이 에너지를 얻습니다. 기원자는 추가 에너지를 얻습니다.\n모든 아군|기원자 합계\n(2) +3|+6\n(4) +6|+10\n\n에너지 순환 · 기원자 4\n각 기원자가 전투 중 첫 번째 스킬 사용을 완료하면 에너지 10을 추가로 얻습니다.";
case Disruptor: return "교란자의 스킬이 적에게 적중하면 3초간 약화시킵니다. 약화된 적의 공격력과 주문력이 감소하고, 4단계부터는 모든 아군이 그 적에게 더 큰 피해를 줍니다.\n공격력·주문력 감소|받는 피해 증가\n(2) 8%|없음\n(4) 12%|+8%\n(6) 18%|+12%\n\n에너지 억제 · 교란자 6\n각 적이 처음 약화될 때 3초간 에너지 획득량이 25% 감소합니다.";
case Assassin: return "암살자의 치명타 확률과 피해 배율이 증가합니다. 스킬의 직접 피해에도 치명타가 적용됩니다. 고정 피해는 제외됩니다.\n치명타 확률|치명타 피해 배율\n(2) +12%p|+15%p\n(3) +20%p|+25%p\n\n그림자 습격 · 암살자 3\n각 암살자가 전투 중 처음 적 처치에 관여하면 1.2초간 은신합니다. 다음 기본 공격이 공격력의 20%만큼 추가 피해를 줍니다.\n은신  적의 공격 대상으로 지정되지 않지만 광역 피해는 받을 수 있습니다.";
case Supporter: return "지원가가 스킬을 마치면 자신을 포함해 남은 체력 비율이 가장 낮은 아군에게 4초간 보호막을 부여합니다.\n(2) 보호막 80을 부여합니다.\n(4) 보호막 140을 부여하고 에너지 8을 회복시킵니다.\n\n발동 제한\n보호막  지원가마다 4초에 한 번 부여합니다.\n에너지  받는 아군마다 6초에 한 번 회복합니다.";
default: return ""; } }
}
}
