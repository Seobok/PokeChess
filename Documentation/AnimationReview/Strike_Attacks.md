# 기본 공격 Strike 전환

후속 변경: Batch 3 사용자 메모에 따라 괴력몬의 기본 공격만 Punch로 변경했다. 아래 77종은 Strike 일괄 전환 당시 기록이다.

2026-12-02 사용자 요청: 기존 Strike 애니메이션이 있는 유닛은 기본 공격을 Strike로 변경한다.

- Unity Editor에서 전체 PokemonVisualData를 조사했다. XML의 CopyOf 별칭은 실제 원본까지 해석하고 이미지 존재를 확인했다.
- **77종**의 Attack을 Strike로 변경해 저장했다. Strike를 사용할 수 없는 **32종**은 기존 공격 모션을 유지했다.
- 런타임 미등록 Strike **52종**을 Unity Sprite Importer로 추가 등록했다. 방향별 프레임·원본 시간·HitFrame·Shadow 시트의 접지 오프셋을 함께 등록했다.
- 효과 판정 시점은 기존 공격 타이밍을 사용한다. 몸동작의 원본 HitFrame을 그 시점에 맞추며 전투 수치·투사체 판정은 변경하지 않았다.
- 앞서 선정한 기술 모션·잠만보 수면·디그다/파이어 숨김 설정은 유지한다. 이번 변경 대상은 Visual.Attack이다.

## 검증

77종 모두 실제 PokemonSpriteView의 기본 공격 Snapshot 재생을 호출하여 각 방향에서 핵심 프레임의 Sprite 참조가 일치하는지 확인했다. 프레임·접지 배열과 누락 Sprite도 검사했다. 실제 플레이의 자연스러움은 별도 화면 검수 대상이다.

[적용 대상·결과 전체 목록](../../TestResults/StrikeAttacks/applied.json)

재적용 도구: `AgentScripts/ApplyStrikeAttacks.cs`. 연결된 Editor의 편집 모드에서 `unity command run_script --file AgentScripts/ApplyStrikeAttacks.cs --timeout_ms 180000 --timeout 200`으로 실행한다. 등록된 모션은 중복 생성하지 않는다. 재실행 시 changed는 그 실행에서 새로 변경한 수이며 eligible은 Strike 적용 대상 수다.
