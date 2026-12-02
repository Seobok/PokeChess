# 전체 스킬 몸동작 검수 적용 (Batch 3)

2026-12-02. 사용자 제공 `animation-review-notes (3).json`의 선택값과 메모를 실제 Unity Editor에 적용했다.

## 적용 범위

- 원본 109종 중 모션 선택값이 있는 106종을 확인했다. 메모가 없어도 선택 모션·핵심 프레임을 적용했다. 원본의 검수 상태 문자열도 적용 보고서에 보존한다.
- 디그다·파이어는 새 몸동작 선택 없이 기존 숨김/출현 설정을 유지한다. 삐삐는 선택값이 비어 있으므로 기존 설정을 유지한다.
- 잠만보 Stomp는 일반 시전 동작을 덮어쓰는 대신 수면 중 7~10번 반복 설정을 유지한다.
- 파르셀은 메모의 6번 발사·3번부터 반복을 유지한다. 원본 숫자 입력란의 2번보다 구체적인 메모를 우선했다.
- 괴력몬은 메모에 따라 기본 공격을 Punch, 별도 스킬 몸동작을 Idle로 설정했다. 다른 유닛의 기본 공격 설정은 유지한다.
- JSON의 cast/post는 미리보기 조절값이다. 실제 시전·후딜·스킬 수치·상태 판정은 수정하지 않았다.

## 별도 메모 처리

| 대상 | 적용 |
| --- | --- |
| 프테라 | Shoot 충전 1~2번 반복, 발사 4~10번 |
| 망나뇽 | Shoot 충전 2번 유지, 발사 3~10번 |
| 골덕 | Shoot 충전 1~2번 반복, 발사 3~9번 |
| 시드라 | Shoot 충전 1번 유지, 이후 발사 구간 2번부터 |
| 거북왕 | Shoot 발사 중 2번 유지 |
| 프리져 | Shoot 12~18번만 사용 |
| 독침붕 | Jab 5·9번을 실제 두 타격 스텝에 각각 정렬 |
| 두트리오 | Jab 5·7·9번을 실제 세 발사 스텝에 각각 정렬 |
| 폴리곤 | Shoot 0~4번 구간을 실제 세 발사 시점에 맞춰 반복 |
| 일반 반복 타격 선택 | 해당 기술에 실제 다중 피해/발사 스텝이 있으면 선택 핵심 프레임을 각 스텝에 맞춰 반복. 단일 스텝이면 한 번 재생 |

모든 번호는 도구와 동일하게 0부터다. 충전/발사 구간이 명시된 항목은 메모의 구간 경계를 우선한다. 시드라는 1번 이후인 2번부터 발사 구간으로 해석했다.

장식용 BeforeEffect 투사체가 먼저 출발하는 기술은 몸의 핵심 발사 프레임을 그 출발 시점에 맞춘다. Core가 실제 투사체를 생성하는 기술은 실제 발사 스텝 시점을 사용한다. 판정 이벤트나 투사체 도착 시점은 바꾸지 않았다.

## 이펙트 중지

다음 카탈로그 항목을 Disabled로 보존하여 재생만 차단했다. 원본 이미지·등록 항목·실제 상태 효과는 삭제하지 않는다.

- PsychicDefenseBreak: 후딘·뮤츠·야도란
- AcidDefenseBreak / AcidDefenseDown: 아보크·냄새꼬
- SurfAttackSpeedDown: 신뇽
- SkullBashDefense: 어니부기

검수 페이지에서도 중지된 항목은 이펙트 목록에서 제외한다.

## 근거와 재적용

- [사용자 원본](review-notes-batch3.original.json)
- [실제 에셋 적용 보고서](../../TestResults/SkillReviewBatch3/applied.json)
- 도구: `AgentScripts/ApplySkillReviewBatch3.cs`. 연결된 Editor의 편집 모드에서 `unity command run_script --file AgentScripts/ApplySkillReviewBatch3.cs --timeout_ms 180000 --timeout 200` 실행.
- 검수 진행 표는 아래와 같다. 초기 progress.csv를 최신 적용 완료 목록으로 취급하지 않는다.

## 전체 적용 현황

| ID | 이름 | 원본 상태 | 적용 모션 | 핵심 프레임 | 비고 |
| --- | --- | --- | --- | --- | --- |
| abra | 캐이시 | 선택완료 | Charge | 5 | 메모 반영 |
| aerodactyl | 프테라 | 선택완료 | Shoot | 4 | 메모 반영 |
| alakazam | 후딘 | 선택완료 | Shoot | 6 | 메모 반영 |
| arbok | 아보크 | 선택완료 | Shoot | 4 | 메모 반영 |
| arcanine | 윈디 | 선택완료 | Shoot | 4 | 메모 반영 |
| articuno | 프리져 | 선택완료 | Shoot | 12 | 메모 반영 |
| beedrill | 독침붕 | 선택완료 | Jab | 5 | 메모 반영 |
| blastoise | 거북왕 | 선택완료 | Shoot | 2 | 메모 반영 |
| bulbasaur | 이상해씨 | 선택완료 | Shoot | 2 | 메모 반영 |
| butterfree | 버터플 | 선택완료 | Shoot | 13 | 선택값 반영 |
| caterpie | 캐터피 | 선택완료 | Shoot | 6 | 선택값 반영 |
| chansey | 럭키 | 선택완료 | Shoot | 10 | 선택값 반영 |
| charizard | 리자몽 | 선택완료 | Shoot | 2 | 메모 반영 |
| charmander | 파이리 | 미검수 | Charge | 5 | 선택값 반영 |
| charmeleon | 리자드 | 선택완료 | Attack | 8 | 선택값 반영 |
| clefable | 픽시 | 선택완료 | Charge | 4 | 선택값 반영 |
| clefairy | 삐삐 | 미검수 | Charge | -1 | 기존 설정 유지 |
| cloyster | 파르셀 | 선택완료 | Shoot | 6 | 메모 반영 |
| cubone | 탕구리 | 선택완료 | Strike | 4 | 선택값 반영 |
| diglett | 디그다 | 선택완료 | Charge | -1 | 기존 설정 유지 |
| dodrio | 두트리오 | 선택완료 | Jab | 5 | 메모 반영 |
| doduo | 두두 | 선택완료 | Jab | 4 | 선택값 반영 |
| dragonair | 신뇽 | 선택완료 | Shoot | 4 | 메모 반영 |
| dragonite | 망나뇽 | 선택완료 | Shoot | 4 | 메모 반영 |
| dratini | 미뇽 | 선택완료 | RearUp | 4 | 선택값 반영 |
| dugtrio | 닥트리오 | 선택완료 | Charge | 5 | 선택값 반영 |
| ekans | 아보 | 선택완료 | Shoot | 5 | 선택값 반영 |
| electabuzz | 에레브 | 선택완료 | Punch | 5 | 선택값 반영 |
| electrode | 붐볼 | 선택완료 | Shoot | 5 | 선택값 반영 |
| farfetchd | 파오리 | 선택완료 | Charge | 5 | 선택값 반영 |
| gastly | 고오스 | 선택완료 | Shoot | 4 | 선택값 반영 |
| gengar | 팬텀 | 후보검토 | Shoot | 6 | 선택값 반영 |
| geodude | 꼬마돌 | 선택완료 | Shoot | 5 | 선택값 반영 |
| gloom | 냄새꼬 | 선택완료 | Shoot | 4 | 메모 반영 |
| golduck | 골덕 | 선택완료 | Shoot | 3 | 메모 반영 |
| golem | 딱구리 | 선택완료 | Withdraw | 1 | 선택값 반영 |
| graveler | 데구리 | 선택완료 | Charge | 5 | 선택값 반영 |
| growlithe | 가디 | 선택완료 | Shoot | 3 | 선택값 반영 |
| haunter | 고우스트 | 선택완료 | Shoot | 5 | 선택값 반영 |
| hitmonlee | 시라소몬 | 선택완료 | Kick | 4 | 선택값 반영 |
| horsea | 쏘드라 | 선택완료 | Shoot | 3 | 선택값 반영 |
| ivysaur | 이상해풀 | 선택완료 | Shoot | 2 | 선택값 반영 |
| jigglypuff | 푸린 | 선택완료 | Shoot | 6 | 선택값 반영 |
| jynx | 루주라 | 선택완료 | Shoot | 3 | 선택값 반영 |
| kabuto | 투구 | 선택완료 | Shoot | 6 | 선택값 반영 |
| kabutops | 투구푸스 | 선택완료 | MultiStrike | 3 | 선택값 반영 |
| kadabra | 윤겔라 | 선택완료 | Shoot | 6 | 선택값 반영 |
| kakuna | 딱충이 | 선택완료 | Charge | 5 | 선택값 반영 |
| kangaskhan | 캥카 | 선택완료 | Strike | 4 | 선택값 반영 |
| koffing | 또가스 | 선택완료 | Shoot | 7 | 선택값 반영 |
| lapras | 라프라스 | 선택완료 | Shoot | 4 | 선택값 반영 |
| machamp | 괴력몬 | 미검수 | Idle | -1 | 기본 공격 Punch / 별도 시전 모션 없음 |
| machoke | 근육몬 | 선택완료 | Kick | 7 | 선택값 반영 |
| machop | 알통몬 | 선택완료 | Kick | 5 | 선택값 반영 |
| magnemite | 코일 | 선택완료 | SpAttack | 5 | 선택값 반영 |
| magneton | 레어코일 | 선택완료 | SpAttack | 5 | 선택값 반영 |
| mankey | 망키 | 선택완료 | MultiStrike | 5 | 선택값 반영 |
| marowak | 텅구리 | 선택완료 | Shoot | 3 | 선택값 반영 |
| meowth | 나옹 | 선택완료 | Shoot | 6 | 선택값 반영 |
| metapod | 단데기 | 선택완료 | Charge | 5 | 선택값 반영 |
| mew | 뮤 | 선택완료 | Shoot | 7 | 선택값 반영 |
| mewtwo | 뮤츠 | 선택완료 | Shoot | 7 | 메모 반영 |
| moltres | 파이어 | 선택완료 | Charge | -1 | 기존 설정 유지 |
| mr-mime | 마임맨 | 선택완료 | Shoot | 8 | 선택값 반영 |
| nidoking | 니드킹 | 선택완료 | Rumble | 11 | 선택값 반영 |
| nidoqueen | 니드퀸 | 선택완료 | Shoot | 4 | 선택값 반영 |
| nidoran-f | 니드런♀ | 선택완료 | Shoot | 5 | 선택값 반영 |
| nidoran-m | 니드런♂ | 선택완료 | Shoot | 4 | 선택값 반영 |
| nidorina | 니드리나 | 선택완료 | MultiScratch | 5 | 선택값 반영 |
| nidorino | 니드리노 | 선택완료 | Shoot | 3 | 선택값 반영 |
| oddish | 뚜벅쵸 | 선택완료 | Shoot | 4 | 선택값 반영 |
| onix | 롱스톤 | 선택완료 | Shoot | 3 | 선택값 반영 |
| paras | 파라스 | 선택완료 | Shoot | 7 | 선택값 반영 |
| parasect | 파라섹트 | 선택완료 | Strike | 3 | 선택값 반영 |
| persian | 페르시온 | 선택완료 | Strike | 5 | 선택값 반영 |
| pidgeot | 피죤투 | 선택완료 | Shoot | 3 | 선택값 반영 |
| pidgeotto | 피죤 | 선택완료 | Shoot | 3 | 선택값 반영 |
| pidgey | 구구 | 선택완료 | Shoot | 3 | 선택값 반영 |
| pikachu | 피카츄 | 선택완료 | Shock | 6 | 선택값 반영 |
| pinsir | 쁘사이저 | 선택완료 | Slice | 6 | 선택값 반영 |
| poliwag | 발챙이 | 선택완료 | Shoot | 2 | 선택값 반영 |
| poliwhirl | 슈륙챙이 | 선택완료 | Shoot | 3 | 선택값 반영 |
| poliwrath | 강챙이 | 선택완료 | Shoot | 5 | 선택값 반영 |
| ponyta | 포니타 | 선택완료 | Shoot | 2 | 선택값 반영 |
| porygon | 폴리곤 | 선택완료 | Shoot | 2 | 메모 반영 |
| primeape | 성원숭 | 선택완료 | Charge | 5 | 선택값 반영 |
| psyduck | 고라파덕 | 선택완료 | Shoot | 4 | 선택값 반영 |
| raichu | 라이츄 | 선택완료 | Shock | 6 | 선택값 반영 |
| rapidash | 날쌩마 | 선택완료 | Shoot | 5 | 선택값 반영 |
| sandshrew | 모래두지 | 선택완료 | Charge | 5 | 선택값 반영 |
| sandslash | 고지 | 선택완료 | Strike | 5 | 선택값 반영 |
| scyther | 스라크 | 선택완료 | Slice | 5 | 선택값 반영 |
| seadra | 시드라 | 선택완료 | Shoot | 3 | 메모 반영 |
| shellder | 셀러 | 선택완료 | Shoot | 3 | 선택값 반영 |
| slowbro | 야도란 | 선택완료 | Shoot | 4 | 메모 반영 |
| slowpoke | 야돈 | 선택완료 | Shoot | 4 | 선택값 반영 |
| snorlax | 잠만보 | 선택완료 | Charge | -1 | 수면 Stomp 7~10 반복 |
| squirtle | 꼬부기 | 선택완료 | Shoot | 4 | 선택값 반영 |
| tangela | 덩쿠리 | 선택완료 | Charge | 5 | 선택값 반영 |
| tentacool | 왕눈해 | 선택완료 | Shoot | 1 | 선택값 반영 |
| tentacruel | 독파리 | 선택완료 | Shoot | 3 | 선택값 반영 |
| venusaur | 이상해꽃 | 선택완료 | Shoot | 2 | 선택값 반영 |
| vileplume | 라플레시아 | 선택완료 | Shoot | 2 | 선택값 반영 |
| voltorb | 찌리리공 | 선택완료 | Charge | 5 | 선택값 반영 |
| wartortle | 어니부기 | 선택완료 | Withdraw | 1 | 메모 반영 |
| weedle | 뿔충이 | 선택완료 | Shoot | 3 | 선택값 반영 |
| weezing | 또도가스 | 선택완료 | Shoot | 8 | 선택값 반영 |
| wigglytuff | 푸크린 | 후보검토 | Charge | 5 | 메모 반영 |
| zapdos | 썬더 | 선택완료 | SpAttack | 5 | 선택값 반영 |

## 검증 결과

- [전체 모션 검사](../../TestResults/SkillReviewBatch3/motion-tests.json): **343/343 통과**. 109종 × 3성급의 실제 EffectLab 시전·로컬/Snapshot 프레임 비교(각 90틱), 충전/발사 범위, 연타 마커, 사용 중지 항목, 장식 투사체 출발 자세 등을 포함한다. 테스트에서 유효 타겟을 확보하지 못한 기술의 미시전 상황도 정상 입력 상태로 렌더링하며, 모든 기술의 모든 효과 분기를 검증했다는 의미는 아니다.
- [대표 6종 회귀](../../TestResults/SkillReviewBatch3/pilot-regression.json): **28/28 통과**.
- 검수 페이지 재생성·데이터/초기화/이펙트 전용 영역 검사를 통과했다. 중지 이펙트 제외 후 2,012개 효과 프레임 참조를 확인했다.
- 실제 두 기기 네트워크 경기 및 사람이 보는 동작의 자연스러움·청감 검수는 별도다. Snapshot 비교를 실제 네트워크 검증으로 취급하지 않는다.

- [기존 VFX 회귀](../../TestResults/SkillReviewBatch3/skill-visual-tests.json): 173개 중 154 통과·19 실패. 이전 대표 6종 작업 당시 결과와 실패 이름·메시지가 모두 동일하다. 기존 크기 기대값 불일치이며 새 실패는 없다. 이펙트 중지 요구에 맞춰 수정한 방어 연출 검사도 통과했다.
