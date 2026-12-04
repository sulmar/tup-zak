## Diagram sekwecji - Wyznaczanie ściezki do czynnego automatu z kawą

```plantuml
@startuml

title Wyznaczanie ścieżki do czynnego automatu z kawą

actor Student

participant "Asystent AI" as Assistant
participant "Katalog miejsc" as Catalog
participant "Automat z kawą" as Machine
participant "Planer trasy" as RoutePlanner

Student -> Assistant: Jak dotrzeć do czynnego automatu z kawą?

activate Assistant

Assistant -> Catalog: Wyszukaj automaty z kawą
Catalog --> Assistant: Lista automatów

loop Dla każdego automatu
    Assistant -> Machine: Sprawdź stan
    Machine --> Assistant: Aktualny stan
end

alt Istnieją czynne automaty

    Assistant -> RoutePlanner: Wyznacz najkrótszą ścieżkę\n(pozycja studenta, czynne automaty)
    activate RoutePlanner
    RoutePlanner --> Assistant: Najkrótsza ścieżka
    deactivate RoutePlanner

    Assistant --> Student: Wskazówki dotarcia

else Brak czynnych automatów

    Assistant --> Student: Brak dostępnych automatów

end

deactivate Assistant

@enduml
```