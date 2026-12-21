using System;
using System.Collections.Generic;
using System.Text;
using IdleClickerPeriodicTable.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using BigInteger = System.Numerics.BigInteger;

namespace IdleClickerPeriodicTable.Presentation
{
    /// <summary>El plano se edita con la cuadrícula, los paneles y los huecos de módulos que ya trae la escena.</summary>
    public sealed class ProductionBlueprintView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        /// <summary>El área visible del plano recorta los módulos y las conexiones que quedan fuera.</summary>
        [SerializeField] RectTransform viewport;
        /// <summary>El gráfico dibuja la cuadrícula, las conexiones y la vista previa de colocación.</summary>
        [SerializeField] BlueprintLines lines;
        /// <summary>La representación compacta muestra los módulos que no usan un hueco detallado de la vista.</summary>
        [SerializeField] BlueprintOverview overview;
        /// <summary>Los huecos preparados en la escena se reutilizan para mostrar los módulos visibles con detalle.</summary>
        [SerializeField] BlueprintModuleView[] slots;
        /// <summary>Controles de selección y filas para las unidades fabricadas.</summary>
        [SerializeField] Text[] elementLabels, paletteLabels;
        /// <summary>Guía del elemento, ayuda de uso y avisos breves.</summary>
        [SerializeField] Text guide, controls, feedback, centerLabel;
        /// <summary>Los botones permiten acercar o alejar el plano dentro de los pasos de zoom disponibles.</summary>
        [SerializeField] Button zoomInButton, zoomOutButton;
        /// <summary>El texto muestra el porcentaje de zoom aplicado al plano.</summary>
        [SerializeField] Text zoomLabel;
        /// <summary>Panel flotante para consultar un módulo y menú de acciones del botón derecho.</summary>
        [SerializeField] RectTransform tooltipPanel, actionsPanel;
        /// <summary>Los textos muestran la información del módulo y las acciones de purgar, retirar o desconectar.</summary>
        [SerializeField] Text tooltipText, purgeLabel, removeLabel, disconnectLabel;

        /// <summary>El elemento cuyo plano está abierto se destaca con este color.</summary>
        static readonly Color32 SelectedColor = new(45, 99, 129, 255);
        /// <summary>Los elementos investigados que no están seleccionados usan este fondo.</summary>
        static readonly Color32 ElementColor = new(40, 61, 82, 255);
        /// <summary>Los modelos con unidades disponibles para colocar usan este fondo.</summary>
        static readonly Color32 AvailableColor = new(38, 65, 87, 255);
        /// <summary>Los modelos sin unidades libres usan este fondo.</summary>
        static readonly Color32 UnavailableColor = new(37, 46, 61, 255);
        /// <summary>La mitad del lado de un puerto marca la distancia admitida al pulsarlo.</summary>
        const float PortHit = BlueprintLines.PortSize / 2f;
        /// <summary>Los siete pasos de zoom van del tamaño original a un octavo.</summary>
        static readonly float[] ZoomSteps = { 1, 0.75f, 0.5f, 0.375f, 0.25f, 0.1875f, 0.125f };
        /// <summary>La guía y los avisos de módulos reutilizan este constructor de texto.</summary>
        readonly StringBuilder text = new();
        /// <summary>La lista reutilizable reúne los módulos visibles que se dibujan de forma compacta.</summary>
        readonly List<BlueprintModule> compactModules = new();
        /// <summary>La sesión aporta los planos, el inventario y los avisos de cambios y producción.</summary>
        GameSession session;
        /// <summary>El plano seleccionado recibe las operaciones de edición y aporta los módulos de la vista.</summary>
        BlueprintPlan plan;
        /// <summary>Cada fila del listado conserva el modelo que permite colocar en el plano.</summary>
        BlueprintModel[] palette;
        /// <summary>Los fondos de los selectores y del inventario se guardan para no buscarlos en cada refresco.</summary>
        Image[] elementBackgrounds, paletteBackgrounds;
        /// <summary>Las últimas cantidades mostradas permiten actualizar solo las filas del inventario que cambian.</summary>
        int[] lastAvailable;
        /// <summary>El rectángulo de la vista permite situar los paneles flotantes sin que salgan de sus límites.</summary>
        RectTransform root;
        /// <summary>Se conservan los módulos del menú de acciones, del aviso, de la salida pendiente y del posible movimiento.</summary>
        BlueprintModule contextModule, hovered, pendingOutput, moveCandidate;
        /// <summary>El modelo elegido en el inventario queda preparado para colocarlo al terminar el arrastre.</summary>
        BlueprintModel paletteCandidate;
        /// <summary>Estos estados distinguen la salida de residuo, el inicio de un enlace, el arrastre y el desplazamiento del plano.</summary>
        bool pendingWaste, startingLink, dragging, panning;
        /// <summary>Se guardan el puntero local, el desplazamiento del plano y la última posición del ratón en pantalla.</summary>
        Vector2 pointer, pan, lastMouse;
        /// <summary>El aviso breve permanece visible mientras quede tiempo real antes de ocultarlo.</summary>
        float feedbackTime;
        /// <summary>La última cantidad almacenada permite saber cuándo hace falta actualizar la guía.</summary>
        BigInteger lastStored = -1;
        /// <summary>El último estado del objetivo permite refrescar la guía si se alcanza o deja de cumplirse.</summary>
        bool lastGoal;
        /// <summary>El índice selecciona uno de los pasos de zoom preparados.</summary>
        int zoomIndex;
        /// <summary>El factor del paso actual se aplica al tamaño y a las coordenadas del plano.</summary>
        float Zoom => ZoomSteps[zoomIndex];

        /// <summary>Se preparan las listas reutilizables y se localizan los fondos de los controles de la escena.</summary>
        void Awake()
        {
            root = (RectTransform)transform;
            palette = new BlueprintModel[paletteLabels.Length];
            lastAvailable = new int[paletteLabels.Length];
            elementBackgrounds = CacheBackgrounds(elementLabels);
            paletteBackgrounds = CacheBackgrounds(paletteLabels);
        }

        /// <summary>Se escuchan los cambios de la partida y del idioma y se recupera el último plano disponible.</summary>
        void OnEnable()
        {
            session = GameSession.Instance;

            if (session?.Blueprints == null)
                return;

            session.Changed += RefreshProgress;
            session.ProductionTick += ShowProduction;
            GamePreferences.Changed += RefreshLanguage;
            string selected = session.Blueprints.SelectedElement;
            Select(selected != null && session.ProductionResearch.IsResearched(selected) ? selected : FirstAvailable());
        }

        /// <summary>Se deja de escuchar a la sesión y a las opciones de idioma al salir de la pantalla.</summary>
        void OnDisable()
        {
            if (session != null)
            {
                session.Changed -= RefreshProgress;
                session.ProductionTick -= ShowProduction;
            }

            GamePreferences.Changed -= RefreshLanguage;
        }

        /// <summary>Se atienden Escape y el movimiento del ratón, avanzan los textos flotantes y caducan los avisos breves.</summary>
        void Update()
        {
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                ResetInteraction();
                RedrawLines();
            }

            if (Mouse.current != null)
            {
                Vector2 mouse = Mouse.current.position.ReadValue();

                if (mouse != lastMouse)
                    TrackPointer(mouse);
            }

            for (int i = 0; i < slots.Length && slots[i].Module != null; i++)
                slots[i].Advance(Time.deltaTime);

            if (feedbackTime > 0)
            {
                feedbackTime -= Time.unscaledDeltaTime;

                if (feedbackTime <= 0)
                    feedback.text = string.Empty;
            }
        }

        /// <summary>Selecciona un plano, elige la procedencia de un arrastre o abre acciones del módulo.</summary>
        public void OnPointerDown(PointerEventData eventData)
        {
            TrackPointer(eventData.position);

            if (eventData.button == PointerEventData.InputButton.Left)
            {
                PressLeft(eventData.position);
                return;
            }

            if (eventData.button != PointerEventData.InputButton.Right || !OverViewport(eventData.position) || plan == null)
                return;

            ResetInteraction();
            contextModule = PointedModule();

            if (contextModule != null)
                OpenActions(eventData.position);

            RedrawLines();
        }

        /// <summary>Termina el desplazamiento, confirma un enlace o suelta la máquina en una celda válida.</summary>
        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;

            panning = false;
            TrackPointer(eventData.position);

            if (pendingOutput != null)
            {
                if ((!startingLink || dragging) && OverViewport(eventData.position))
                    FinishLink();
                else if (dragging || !OverViewport(eventData.position))
                    pendingOutput = null;
            }
            else if (dragging && OverViewport(eventData.position))
                DropModule();

            startingLink = dragging = false;
            moveCandidate = null;
            paletteCandidate = null;
            RedrawLines();
        }

        /// <summary>Inicia el desplazamiento desde una casilla libre o prepara la vista previa del arrastre.</summary>
        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;

            if (panning)
            {
                pendingOutput = null;
                startingLink = false;
                RedrawLines();
            }
            else
                dragging = pendingOutput != null || moveCandidate != null || paletteCandidate != null;

            HideTooltip();
        }

        /// <summary>Desplaza el plano si el arrastre izquierdo empezó en una casilla libre.</summary>
        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;

            TrackPointer(eventData.position);

            if (panning)
            {
                Vector2 previous = ViewportPoint(eventData.position - eventData.delta);
                pan += pointer - previous;
                ClampPan();
                RefreshBoard();
            }
        }

        /// <summary>El resultado del arrastre ya se confirma en OnPointerUp, aquí no hace falta repetirlo.</summary>
        public void OnEndDrag(PointerEventData eventData) { }

        /// <summary>Amplía alrededor del puntero mientras esté sobre el plano.</summary>
        public void OnScroll(PointerEventData eventData)
        {
            if (eventData.scrollDelta.y == 0 || !OverViewport(eventData.position))
                return;

            lastMouse = eventData.position;
            ChangeZoom(eventData.scrollDelta.y > 0 ? -1 : 1, ViewportPoint(lastMouse));
        }

        /// <summary>Amplía alrededor del centro de la vista hasta el tamaño original.</summary>
        public void ZoomIn() => ChangeZoom(-1, Vector2.zero);

        /// <summary>Aleja alrededor del centro de la vista hasta un octavo del tamaño original.</summary>
        public void ZoomOut() => ChangeZoom(1, Vector2.zero);

        /// <summary>Se cambia un paso de zoom manteniendo el punto de anclaje en su sitio y se reajusta la vista.</summary>
        void ChangeZoom(int direction, Vector2 anchor)
        {
            int next = Mathf.Clamp(zoomIndex + direction, 0, ZoomSteps.Length - 1);

            if (plan == null || next == zoomIndex)
                return;

            Vector2 boardPoint = ToBoard(anchor);
            zoomIndex = next;
            pan = anchor - boardPoint * Zoom;
            ClampPan();
            RefreshZoomControls();
            RefreshBoard();
            TrackPointer(lastMouse);
        }

        /// <summary>El clic izquierdo selecciona un elemento, aplica una acción o prepara un enlace, una colocación o un desplazamiento.</summary>
        void PressLeft(Vector2 screen)
        {
            for (int i = 0; i < elementLabels.Length; i++)
                if (Hit(elementLabels[i], screen))
                {
                    session.Audio.Click(session.ProductionResearch.IsResearched(BlueprintCatalog.Elements[i]));
                    Select(BlueprintCatalog.Elements[i]);
                    return;
                }

            if (contextModule != null)
            {
                ApplyAction(screen);

                if (OverViewport(screen))
                    RedrawLines();

                return;
            }

            if (plan == null)
                return;

            for (int i = 0; i < paletteLabels.Length; i++)
                if (Hit(paletteLabels[i], screen))
                {
                    pendingOutput = null;

                    session.Audio.Click(lastAvailable[i] > 0);

                    if (lastAvailable[i] > 0)
                        paletteCandidate = palette[i];
                    else if (palette[i]?.Kind == BlueprintModelKind.Destination)
                        Notify("blueprint.container_placed");
                    else
                        Notify("blueprint.no_stock");

                    RedrawLines();
                    return;
                }

            if (!OverViewport(screen))
                return;

            BlueprintModule module = PointedModule();

            if (module == null)
            {
                panning = true;
                return;
            }

            if (pendingOutput != null)
                return;

            Vector2 local = ToBoard(pointer) - BlueprintLines.Position(module);

            if (module.Model.Waste != null && OverPort(local, BlueprintLines.OutputOffset(true)))
                StartLink(module, true);
            else if (module.Model.Output != null && OverPort(local, BlueprintLines.OutputOffset(false)))
                StartLink(module, false);
            else if (!module.IsFixed)
            {
                session.Audio.Click();
                moveCandidate = module;
            }
        }

        /// <summary>Se conserva la salida elegida y se inicia la línea provisional hasta el puntero.</summary>
        void StartLink(BlueprintModule module, bool waste)
        {
            session.Audio.Click();
            pendingOutput = module;
            pendingWaste = waste;
            startingLink = true;
            HideTooltip();
            RedrawLines();
        }

        /// <summary>Se intenta unir la salida pendiente con la entrada señalada y se avisa si la conexión no es válida.</summary>
        void FinishLink()
        {
            BlueprintModule receiver = PointedModule();

            if (receiver != null)
            {
                Vector2 local = ToBoard(pointer) - BlueprintLines.Position(receiver);

                for (int i = 0; i < receiver.Model.Inputs.Count; i++)
                {
                    if (!OverPort(local, BlueprintLines.InputOffset(i, receiver.Model.Inputs.Count)))
                        continue;

                    BlueprintConnectionResult result = plan.Connect(pendingOutput, pendingWaste, receiver, i);

                    session.Audio.Click(result == BlueprintConnectionResult.Connected);

                    if (result != BlueprintConnectionResult.Connected)
                        Notify(result switch
                        {
                            BlueprintConnectionResult.Incompatible => "blueprint.incompatible",
                            BlueprintConnectionResult.Duplicate => "blueprint.duplicate",
                            _ => "blueprint.invalid_link"
                        });

                    pendingOutput = null;
                    RefreshBoard();
                    return;
                }
            }

            session.Audio.Click(false);
            pendingOutput = null;
        }

        /// <summary>Se intenta mover o colocar el módulo en la celda señalada y se refrescan el plano y el inventario.</summary>
        void DropModule()
        {
            (int x, int y) = PointedCell();
            bool success = moveCandidate != null ? plan.Move(moveCandidate, x, y) :
                paletteCandidate != null && plan.Place(paletteCandidate.Id, x, y) != null;

            session.Audio.Click(success);

            if (!success)
                Notify("blueprint.occupied");
            else
                RefreshPalette();

            RefreshBoard();
        }

        /// <summary>Se aplica la acción pulsada del menú del módulo y después se cierra el menú y se actualiza la vista.</summary>
        void ApplyAction(Vector2 screen)
        {
            if (contextModule.HasCycle && Hit(purgeLabel, screen))
            {
                session.Audio.Click();
                plan.Purge(contextModule);
            }
            else if (!contextModule.IsFixed && Hit(removeLabel, screen))
            {
                session.Audio.Click();
                plan.Remove(contextModule);
                RefreshPalette();
            }
            else if (Hit(disconnectLabel, screen))
            {
                session.Audio.Click();
                plan.Disconnect(contextModule);
            }

            contextModule = null;
            actionsPanel.gameObject.SetActive(false);
            RefreshBoard();
            RefreshGuide();
        }

        /// <summary>El menú aparece junto al puntero y solo muestra las acciones que admite el módulo elegido.</summary>
        void OpenActions(Vector2 screen)
        {
            HideTooltip();
            session.Audio.Click();
            purgeLabel.transform.parent.gameObject.SetActive(contextModule.HasCycle);
            removeLabel.transform.parent.gameObject.SetActive(!contextModule.IsFixed);
            PositionPanel(actionsPanel, screen, 12);
            actionsPanel.gameObject.SetActive(true);
        }

        /// <summary>Se abre el plano de un elemento investigado o se limpia la selección, y se actualizan los textos y el centrado.</summary>
        void Select(string element)
        {
            if (element != null && !session.ProductionResearch.IsResearched(element))
                return;

            plan = element == null ? null : session.Blueprints.Select(element);
            feedbackTime = 0;
            feedback.text = string.Empty;
            RefreshLanguage();
            CenterView();
        }

        /// <summary>Vuelve a mostrar la fuente centrada y cancela las acciones de puntero pendientes.</summary>
        public void CenterView()
        {
            pan = plan?.Source != null ? -BlueprintLines.Position(plan.Source) * Zoom : Vector2.zero;
            ClampPan();
            ResetInteraction();
            RefreshBoard();
        }

        /// <summary>Se abre el primer plano disponible si no había ninguno, o se actualizan el selector y el inventario.</summary>
        void RefreshProgress()
        {
            string first = FirstAvailable();

            if (plan == null && first != null)
                Select(first);
            else
            {
                RefreshElements();
                RefreshPalette();
            }
        }

        /// <summary>Se traducen los controles y se fuerza el refresco de los textos del elemento, el inventario y los paneles.</summary>
        void RefreshLanguage()
        {
            controls.text = GamePreferences.Translate("blueprint.controls");
            centerLabel.text = GamePreferences.Translate("blueprint.center");
            purgeLabel.text = GamePreferences.Translate("blueprint.purge");
            removeLabel.text = GamePreferences.Translate("blueprint.remove");
            disconnectLabel.text = GamePreferences.Translate("blueprint.disconnect");
            Array.Fill(lastAvailable, -1);
            RefreshElements();
            RefreshPalette();
            RefreshZoomControls();
            RefreshGuide();
            RefreshTooltip();
        }

        /// <summary>El selector solo muestra los elementos investigados y destaca el que corresponde al plano abierto.</summary>
        void RefreshElements()
        {
            for (int i = 0; i < elementLabels.Length; i++)
            {
                string element = BlueprintCatalog.Elements[i];
                bool visible = session.ProductionResearch.IsResearched(element);
                SetActive(elementBackgrounds[i], visible);

                if (visible)
                {
                    SetText(elementLabels[i], ElementName(element));
                    elementBackgrounds[i].color = element == plan?.Element ? SelectedColor : ElementColor;
                }
            }
        }

        /// <summary>El listado muestra los modelos fabricados y los contenedores del plano, con sus unidades libres para colocar.</summary>
        void RefreshPalette()
        {
            int row = 0;

            if (plan != null)
                foreach (BlueprintModel model in BlueprintCatalog.ForElement(plan.Element))
                {
                    if (model.Kind != BlueprintModelKind.Destination && session.ProductionResearch.Count(model.Id) <= 0)
                        continue;

                    int available = plan.Available(model.Id);
                    SetActive(paletteBackgrounds[row], true);

                    if (palette[row] != model || lastAvailable[row] != available)
                    {
                        palette[row] = model;
                        lastAvailable[row] = available;
                        paletteBackgrounds[row].color = available > 0 ? AvailableColor : UnavailableColor;
                        string name = GamePreferences.Translate("blueprint.module_name",
                            BlueprintModuleView.Identifier(model), GamePreferences.Translate(model.NameKey));
                        paletteLabels[row].text = GamePreferences.Translate("blueprint.stock", name, available);
                    }

                    row++;
                }

            for (; row < palette.Length; row++)
            {
                palette[row] = null;
                SetActive(paletteBackgrounds[row], false);
            }
        }

        /// <summary>La guía reúne la cantidad almacenada, los pasos principales, los tratamientos y el estado del objetivo.</summary>
        void RefreshGuide()
        {
            lastStored = plan?.Stored() ?? 0;
            lastGoal = session.Blueprints.GoalReached;

            if (plan == null)
            {
                guide.text = GamePreferences.Translate("blueprint.no_element");
                return;
            }

            text.Clear();
            text.AppendLine(GamePreferences.Translate("blueprint.guide", ElementName(plan.Element), lastStored, "\n"));
            text.AppendLine(GamePreferences.Translate("blueprint.guide_source"));
            int step = 0;

            foreach (BlueprintModel model in BlueprintCatalog.ForElement(plan.Element))
                if (model.Kind == BlueprintModelKind.Machine || model.Kind == BlueprintModelKind.Storage)
                    text.AppendLine(GamePreferences.Translate("blueprint.step", ++step,
                        GamePreferences.Translate(model.NameKey), BlueprintModuleView.Identifier(model)));

            text.AppendLine().AppendLine(GamePreferences.Translate("blueprint.guide_treatment", "\n"));

            foreach (BlueprintModel model in BlueprintCatalog.ForElement(plan.Element))
                if (model.Kind == BlueprintModelKind.Treatment)
                    text.AppendLine(GamePreferences.Translate("blueprint.module_name", model.Id, GamePreferences.Translate(model.NameKey)));

            if (lastGoal)
                text.AppendLine().Append(GamePreferences.Translate("blueprint.goal"));

            guide.text = text.ToString();
        }

        /// <summary>Al llegar un segundo de producción se actualizan los módulos visibles, sus textos flotantes y los paneles de información.</summary>
        void ShowProduction()
        {
            for (int i = 0; i < slots.Length && slots[i].Module != null; i++)
                slots[i].ShowProduction();

            overview.RefreshStatus();

            if ((plan?.Stored() ?? 0) != lastStored || session.Blueprints.GoalReached != lastGoal)
                RefreshGuide();

            RefreshTooltip();
        }

        /// <summary>Los módulos del área visible se reparten entre los huecos detallados y el dibujo compacto según el zoom y el espacio disponible.</summary>
        void RefreshBoard()
        {
            int slot = 0;
            compactModules.Clear();

            if (plan != null)
            {
                Rect bounds = viewport.rect;
                (int minX, int minY) = CellAt(ToBoard(bounds.min));
                (int maxX, int maxY) = CellAt(ToBoard(bounds.max));

                for (int y = maxY; y >= minY; y--)
                    for (int x = minX; x <= maxX; x++)
                    {
                        BlueprintModule module = plan.At(x, y);

                        if (module == null)
                            continue;

                        if (slot < slots.Length && Zoom >= 0.375f)
                            slots[slot++].Show(module, pan + BlueprintLines.Position(module) * Zoom, Zoom);
                        else
                            compactModules.Add(module);
                    }
            }

            for (int i = slot; i < slots.Length && slots[i].Module != null; i++)
                slots[i].Hide();

            overview.Show(compactModules, pan, Zoom);
            RedrawLines();
        }

        /// <summary>Se refrescan la cuadrícula, las conexiones y la celda provisional del módulo que se arrastra.</summary>
        void RedrawLines()
        {
            Vector2? preview = null;
            bool valid = false;

            if (dragging && (moveCandidate != null || paletteCandidate != null) && OverViewport(lastMouse))
            {
                (int x, int y) = PointedCell();
                preview = new Vector2(x, y) * (BlueprintLines.Cell * Zoom) + pan;
                valid = plan.CanOccupy(x, y, moveCandidate);
            }

            lines.Show(plan, pan, Zoom, pendingOutput, pendingWaste, pointer, preview, valid);
        }

        /// <summary>Se actualiza la posición local del puntero y se muestra u oculta la información del módulo según la interacción en curso.</summary>
        void TrackPointer(Vector2 screen)
        {
            lastMouse = screen;
            pointer = ViewportPoint(screen);

            if (pendingOutput != null || dragging)
                RedrawLines();

            if (panning || (dragging && pendingOutput == null) || contextModule != null || !OverViewport(screen))
            {
                HideTooltip();
                return;
            }

            BlueprintModule module = PointedModule();

            if (hovered != module)
            {
                hovered = module;
                RefreshTooltip();
            }

            if (hovered != null)
                PositionPanel(tooltipPanel, screen, 16);
        }

        /// <summary>El panel del módulo muestra sus materiales, existencias, actividad y acciones, o se oculta si no hay ninguno señalado.</summary>
        void RefreshTooltip()
        {
            if (hovered == null)
            {
                tooltipPanel.gameObject.SetActive(false);
                return;
            }

            BlueprintModel model = hovered.Model;
            string name = GamePreferences.Translate(model.NameKey);
            text.Clear();
            text.AppendLine(GamePreferences.Translate("blueprint.tooltip_name", name));
            text.AppendLine(GamePreferences.Translate("blueprint.kind." + model.Kind));

            if (!hovered.HasCycle)
            {
                string material = model.Kind == BlueprintModelKind.Source ? model.Output : model.Inputs[0];
                text.Append(GamePreferences.Translate("blueprint.unlimited", MaterialName(material)));

                AppendCompatibleModules(material, isOutput: model.Kind == BlueprintModelKind.Source);
                text.AppendLine();

                if (!hovered.IsFixed)
                    text.Append(GamePreferences.Translate("blueprint.module_actions"));
            }
            else
            {
                bool storage = model.Kind == BlueprintModelKind.Storage;
                text.AppendLine(GamePreferences.Translate("blueprint.rate", hovered.Produced, BlueprintModule.CyclesPerSecond));
                text.AppendLine(GamePreferences.Translate("blueprint.activity." + hovered.Activity));

                for (int i = 0; i < model.Inputs.Count; i++)
                    AddBuffer("blueprint.input", model.Inputs[i], hovered.InputBuffer(i), isOutput: false);

                if (model.Output != null)
                    AddBuffer("blueprint.output", model.Output, hovered.OutputBuffer, isOutput: true);

                if (model.Waste != null)
                    AddBuffer("blueprint.waste", model.Waste, hovered.WasteBuffer, isOutput: true);

                if (storage)
                    text.AppendLine(GamePreferences.Translate("blueprint.stored", hovered.Stored));

                text.Append(GamePreferences.Translate("blueprint.module_actions"));
            }

            tooltipText.text = text.ToString();
            tooltipPanel.gameObject.SetActive(true);
        }

        /// <summary>Cada línea indica el material, la ocupación y los códigos del otro extremo de la conexión.</summary>
        /// <param name="key">Clave de traducción para entrada, producto o residuo.</param>
        /// <param name="material">Material que admite o entrega el puerto.</param>
        /// <param name="count">Unidades almacenadas en el búfer.</param>
        /// <param name="isOutput">Las salidas muestran destinos y las entradas muestran orígenes.</param>
        void AddBuffer(string key, string material, int count, bool isOutput)
        {
            text.Append(GamePreferences.Translate(key, MaterialName(material), count, hovered.BufferCapacity));
            AppendCompatibleModules(material, isOutput);
            text.AppendLine();
        }

        /// <summary>Incluye los modelos compatibles del mismo plano, aunque aún no se hayan colocado o conectado.</summary>
        /// <param name="material">Material del puerto de la ficha.</param>
        /// <param name="isOutput">Busca receptores para las salidas y productores de material o residuo para las entradas.</param>
        void AppendCompatibleModules(string material, bool isOutput)
        {
            bool first = true;
            var models = BlueprintCatalog.ForElement(hovered.Model.Element);

            for (int i = 0; i < models.Count; i++)
            {
                BlueprintModel model = models[i];
                bool compatible = isOutput
                    ? model.AcceptsMaterial(material)
                    : model.Output == material || model.Waste == material;

                if (!compatible)
                    continue;

                text.Append(first ? " (" : ", ").Append(BlueprintModuleView.Identifier(model));
                first = false;
            }

            if (!first)
                text.Append(')');
        }

        /// <summary>El panel se coloca junto al puntero y se ajusta para permanecer dentro del rectángulo de la vista.</summary>
        void PositionPanel(RectTransform panel, Vector2 screen, float gap)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out Vector2 position);
            Rect bounds = root.rect;
            Vector2 half = panel.rect.size / 2;
            float x = position.x + gap + half.x;

            if (x + half.x > bounds.xMax)
                x = position.x - gap - half.x;

            panel.anchoredPosition = new(
                Mathf.Clamp(x, bounds.xMin + half.x, bounds.xMax - half.x),
                Mathf.Clamp(position.y, bounds.yMin + half.y, bounds.yMax - half.y));
        }

        /// <summary>Se cancelan los movimientos y enlaces pendientes y se cierran los paneles de acciones e información.</summary>
        void ResetInteraction()
        {
            moveCandidate = contextModule = pendingOutput = null;
            paletteCandidate = null;
            dragging = startingLink = panning = false;
            actionsPanel.gameObject.SetActive(false);
            HideTooltip();
        }

        /// <summary>Se deja de señalar el módulo y se oculta su panel de información si estaba abierto.</summary>
        void HideTooltip()
        {
            hovered = null;

            if (tooltipPanel.gameObject.activeSelf)
                tooltipPanel.gameObject.SetActive(false);
        }

        /// <summary>El desplazamiento se limita para no alejar la vista más allá del tablero, teniendo en cuenta el zoom.</summary>
        void ClampPan()
        {
            float halfBoard = (BlueprintPlan.CellRadius + 0.5f) * BlueprintLines.Cell * Zoom;
            Vector2 limit = Vector2.Max(Vector2.zero, Vector2.one * halfBoard - viewport.rect.size / 2);
            pan.x = Mathf.Clamp(pan.x, -limit.x, limit.x);
            pan.y = Mathf.Clamp(pan.y, -limit.y, limit.y);
        }

        /// <summary>Se consulta el módulo de la celda señalada, o se devuelve un valor nulo si está libre o no hay plano.</summary>
        BlueprintModule PointedModule()
        {
            (int x, int y) = PointedCell();
            return plan?.At(x, y);
        }

        /// <summary>La posición local del puntero se convierte en una celda del tablero.</summary>
        (int, int) PointedCell() => CellAt(ToBoard(pointer));

        /// <summary>Se eliminan el desplazamiento y el zoom para pasar de coordenadas del área visible a coordenadas del tablero.</summary>
        Vector2 ToBoard(Vector2 viewportPosition) => (viewportPosition - pan) / Zoom;

        /// <summary>Los botones de zoom se habilitan según los pasos restantes y el texto muestra el porcentaje actual.</summary>
        void RefreshZoomControls()
        {
            zoomInButton.interactable = plan != null && zoomIndex > 0;
            zoomOutButton.interactable = plan != null && zoomIndex < ZoomSteps.Length - 1;
            zoomLabel.text = GamePreferences.Translate("blueprint.zoom", 100 * Zoom);
        }

        /// <summary>Las coordenadas del tablero se redondean a la celda cuyo centro queda más cerca.</summary>
        static (int, int) CellAt(Vector2 position) => (
            Mathf.FloorToInt(position.x / BlueprintLines.Cell + 0.5f),
            Mathf.FloorToInt(position.y / BlueprintLines.Cell + 0.5f));

        /// <summary>Se comprueba si la posición de pantalla está dentro del área visible del plano.</summary>
        bool OverViewport(Vector2 screen) => RectTransformUtility.RectangleContainsScreenPoint(viewport, screen);

        /// <summary>La posición de pantalla se convierte a coordenadas locales del área visible del plano.</summary>
        Vector2 ViewportPoint(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, screen, null, out var local);
            return local;
        }

        /// <summary>Se muestra el aviso traducido durante tres segundos de tiempo real.</summary>
        void Notify(string key)
        {
            feedback.text = GamePreferences.Translate(key);
            feedbackTime = 3;
        }

        /// <summary>Se busca el primer elemento investigado en el orden del catálogo, o se devuelve un valor nulo si no hay ninguno.</summary>
        string FirstAvailable()
        {
            foreach (string element in BlueprintCatalog.Elements)
                if (session.ProductionResearch.IsResearched(element))
                    return element;

            return null;
        }

        /// <summary>Se localiza una vez el fondo de cada texto, aunque su objeto esté desactivado.</summary>
        static Image[] CacheBackgrounds(Text[] labels)
        {
            var result = new Image[labels.Length];

            for (int i = 0; i < labels.Length; i++)
                result[i] = labels[i].GetComponentInParent<Image>(true);

            return result;
        }

        /// <summary>Un texto solo recibe la pulsación si está activo y la posición queda dentro de su rectángulo.</summary>
        static bool Hit(Text label, Vector2 screen) => label.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(label.rectTransform, screen);

        /// <summary>La posición debe quedar dentro del cuadrado del puerto para poder seleccionarlo.</summary>
        static bool OverPort(Vector2 point, Vector2 port) => Mathf.Abs(point.x - port.x) <= PortHit && Mathf.Abs(point.y - port.y) <= PortHit;

        /// <summary>Se recupera del catálogo el nombre traducido del elemento.</summary>
        static string ElementName(string element) => GamePreferences.Translate(ProductionCatalog.Find(element).NameKey);
        /// <summary>Se busca el nombre del material en el idioma elegido.</summary>
        static string MaterialName(string material) => GamePreferences.Translate("blueprint.material." + material);
        /// <summary>El fondo se activa o desactiva solo cuando su estado actual es distinto del solicitado.</summary>
        static void SetActive(Image image, bool value)
        {
            if (image.gameObject.activeSelf != value)
                image.gameObject.SetActive(value);
        }
        /// <summary>El texto se sustituye solo cuando su contenido es distinto del que se quiere mostrar.</summary>
        static void SetText(Text label, string value)
        {
            if (label.text != value)
                label.text = value;
        }
    }
}
