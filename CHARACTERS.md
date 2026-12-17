# 먼작귀 캐릭터팩

Windows Companion 설정의 **Desktop Companion → Character**에서 고르세요. 기존 랍스터로 돌아가려면 **OpenClaw**를 선택하세요. 캐릭터 변경은 즉시 반영됩니다.

먼작귀 11종은 앱 설치 파일에 함께 들어갑니다. 기존 설정에서 고를 수 있고, 사용 중 네트워크 연결이 필요하지 않습니다.

| 캐릭터 | 메뉴 표기 |
| --- | --- |
| 치이카와 | Chiikawa |
| 하치와레 | Hachiware |
| 우사기 | Usagi |
| 모몽가 | Momonga |
| 시사 | Shisa |
| 랏코 | Rakko |
| 쿠리만주 | Kurimanju |
| 세이렌 | Siren |
| 후루혼야 | Furuhonya |
| 아노코 | Anoko |
| 데카츠요 | Dekatsuyo |

개인 사용을 위한 빌드입니다. 캐릭터가 들어 있는 소스 및 설치 파일을 재배포하지 마세요. 기존 기본 캐릭터는 선택을 되돌리거나 이미지가 정상적으로 읽히지 않을 때도 표시됩니다.

PNG 프레임으로 잘라 기존 Windows Companion의 상태에 연결했습니다. [캐릭터 원본](https://github.com/heelee912/chiikawa-dots-pets/tree/bb96582f525fbdf88a236b4703433ae92bfd5888)

## 빌드에 캐릭터 추가

빌드에 추가할 원본 폴더에는 `pet.json`과 해당 스프라이트시트를 둡니다. Python과 Pillow 환경에서 `python scripts/convert-character-pack.py 원본폴더 src/OpenClaw.Tray.WinUI/Assets/Characters`를 실행한 뒤 다시 패키징합니다. 앱의 기존 설정 화면이 유효한 팩을 자동으로 찾습니다.
