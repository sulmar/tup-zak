# Architektura systemu TupŻak

## Diagram komponentów UML
Na podstawie przypadków użycia oraz diagramów sekwencji wyodrębniono główne komponenty systemu, ich odpowiedzialności i zależności.

![Diagram komponentów](diagrams/component-diagram.svg)

Poziomy abstrakcji
Na powyższym diagramie przedstawiono elementy o różnych poziomach szczegółowości, takie jak użytkownik, aplikacja kliencka, komponenty i baza danych.

Wraz ze wzrostem złożoności systemu przedstawienie całej architektury na jednym diagramie staje się coraz trudniejsze.

## Model C4
Aby uporządkować opis architektury, zastosowano [model C4](https://c4model.com/), który pozwala przedstawiać system na czterech poziomach szczegółowości.



## C1 – Kontekst systemu

Kto korzysta z systemu i z jakimi systemami zewnętrznymi on współpracuje?

![Kontekst systemu](diagrams/c1-context.svg)

[Źródło PlantUML](diagrams/c1-context.puml)

## C2 – Kontenery

Z jakich aplikacji i magazynów danych składa się system?

![Kontenery](diagrams/c2-container.svg)

[Źródło PlantUML](diagrams/c2-container.puml)

## C3 – Komponenty

Z jakich komponentów składa się Backend API i jak ze sobą współpracują?

![Komponenty](diagrams/c3-component.svg)

[Źródło PlantUML](diagrams/c3-component.puml)

## C4 – Kod

Jakie klasy i interfejsy realizują funkcjonalność planera trasy?

![Diagram klas](diagrams/c4-code.svg)

[Źródło PlantUML](diagrams/c4-code.puml)
