## Diagram stanu automatu z kawą

```plantuml
@startuml

state "Wyłączony" as Off
state "Gotowy" as Ready
state "Uszkodzony" as Broken

[*] --> Off

Off --> Ready : włączenie
Off --> Broken : awaria
Off --> Off : wyłączenie

Ready --> Off : wyłączenie
Ready --> Broken : awaria

Broken --> Off : naprawa

@enduml
```