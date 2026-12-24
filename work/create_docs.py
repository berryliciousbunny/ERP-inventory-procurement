from docx import Document
from docx.shared import Inches, Pt, RGBColor
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from pathlib import Path
out=Path.cwd()/'outputs'
out.mkdir(exist_ok=True)
def new(title):
 d=Document()
 s=d.sections[0]
 s.page_width=Inches(8.5); s.page_height=Inches(11)
 s.top_margin=s.bottom_margin=s.left_margin=s.right_margin=Inches(1)
 for st in d.styles:
  if st.type==1:
   st.font.name='Times New Roman'; st.font.size=Pt(12); st.font.color.rgb=RGBColor(0,0,0)
 n=d.styles['Normal'].paragraph_format
 n.space_after=Pt(6); n.line_spacing=1.1
 d.styles['Title'].font.size=Pt(18)
 for name in ['Heading 1','Heading 2']:
  d.styles[name].font.size=Pt(15 if name=='Heading 1' else 13)
 d.add_paragraph(title,'Title')
 d.add_paragraph('ERP Inventory & Procurement | Draft for review | Version 1.0'.replace(' | ',' • '))
 f=s.footer.paragraphs[0]; f.alignment=1
 fld=OxmlElement('w:fldSimple'); fld.set(qn('w:instr'),'PAGE'); f._p.append(fld)
 return d
def h(d,t): d.add_heading(t,1)
def p(d,t): d.add_paragraph(t)
def sub(d,t): d.add_heading(t,2)
def bullets(d,items):
 for t in items: d.add_paragraph(t,'List Bullet')
def save(d,n): d.save(out/n)
d=new('ERP requirements')
h(d,'Purpose and scope')
p(d,'Build a web application for tracking stock and managing purchasing from request through receipt. The proposed first release gives inventory and procurement teams a shared record of quantities, approvals and supplier orders.')
p(d,'This draft assumes a single organization with multiple warehouses. Business rules, targets and ownership require stakeholder confirmation. The supplied brief contains template prompts only.')
h(d,'Business objectives')
bullets(d,['Make available stock visible by item and warehouse.','Track purchasing commitments and receipt status from requisition to purchase order.','Reduce manual reconciliation through a traceable inventory movement ledger.'])
h(d,'Scope')
p(d,'Included in the proposed release are item and supplier records, warehouses, stock balances, receipts, issues, transfers, adjustments, requisitions, approvals, purchase orders and operational reports.')
p(d,'Excluded for the first release are general ledger posting, invoicing and payment, payroll, manufacturing planning, forecasting and external ERP integrations.')
h(d,'Stakeholders')
bullets(d,['Requester submits purchase needs.','Approver reviews requisitions and records decisions.','Buyer maintains suppliers and creates purchase orders.','Warehouse operator receives, issues and transfers stock.','Inventory manager reviews discrepancies and authorizes adjustments.','Administrator maintains application reference data and user role assignments.','Finance viewer reviews purchasing and inventory reports.'])
h(d,'Functional requirements')
for title,body in [
('FR01 Item and warehouse records','Maintain unique item codes, descriptions, units of measure, active status and reorder points. Maintain warehouse codes and names. Prevent new transactions against inactive records.'),
('FR02 Supplier records','Maintain supplier names, contacts and active status. Buyers may select active suppliers for new orders.'),
('FR03 Stock ledger','Record each posted movement with item, warehouse, quantity, type, reference, actor and timestamp. Calculate on-hand stock from posted movements. Prevent negative available stock under the proposed policy.'),
('FR04 Transfers and adjustments','Post paired transfer movements atomically. Require a reason and inventory manager approval for adjustments. Preserve original entries and use reversals for corrections.'),
('FR05 Requisitions','Requesters create drafts with item, quantity, needed date and justification. Submission routes the request for approval. Approvers can approve or reject with a recorded decision.'),
('FR06 Purchase orders','Buyers create orders from approved requisition lines, select a supplier and record quantities, unit prices and currency. Track ordered and received quantities.'),
('FR07 Receiving','Record receipts against open purchase order lines. Support partial receipts and reject quantities above the remaining order quantity unless an approved exception policy is defined.'),
('FR08 Reporting','Provide stock by warehouse, movement history, low-stock items, pending approvals and open purchase orders. Filter by relevant dates and identifiers.'),
('FR09 Traceability','Record document status changes and the actor and time for each change. Link receipts to purchase order lines and resulting stock movements.')]:
 sub(d,title); p(d,body)
h(d,'Technical direction')
p(d,'Use ASP.NET Core with C#, a web interface and a relational database. A proposed implementation uses Entity Framework Core and SQL Server. Confirm hosting, database choice and UI approach before implementation. Use database transactions and concurrency handling for stock posting and receipt updates.')
p(d,'Separate domain rules from web endpoints and data access. Core entities include Item, Warehouse, Supplier, StockMovement, Requisition, RequisitionLine, ApprovalDecision, PurchaseOrder, PurchaseOrderLine and GoodsReceipt. Store quantities and prices as decimals with agreed precision.')
h(d,'Quality requirements')
bullets(d,['Validate required fields and quantities on the server.','Restrict actions to assigned business roles and record relevant business changes.','Test stock calculations, approval transitions, partial receipts and concurrent posting.','Provide clear validation messages and recoverable errors.','Agree measurable response time, availability, retention and backup targets before release.'])
h(d,'Acceptance and milestones')
p(d,'Demonstrate a requisition approved and converted to an order, a partial receipt updating stock, and a traceable movement report. Confirm reconciliation of opening stock plus movements to closing stock.')
bullets(d,['Discovery and rule confirmation — date and owner to be assigned.','Core inventory and purchasing implementation — date and owner to be assigned.','User acceptance testing and handoff — date and owner to be assigned.'])
h(d,'Risks and decisions')
p(d,'Confirm approval thresholds, whether self-approval is allowed, unit conversions, costing method, currency policy and handling of returns. Confirm opening balances and the source of master data. Assign business owners and decision dates during discovery.')
save(d,'01-ERP-Requirements.docx')
d=new('Inventory and procurement use cases')
h(d,'Scope and conventions')
p(d,'These use cases describe the proposed first release. Actors are business roles. Quantities are positive unless an adjustment explicitly records a signed difference. Posting changes stock only after validation succeeds.')
cases=[
('UC01 Maintain item','Administrator','An authorized administrator opens item maintenance.','1. Enter a unique code, name, unit and reorder point. 2. Validate and save the item. 3. Display the saved record.','Duplicate codes or invalid units prevent saving.','Item is available for new transactions when active.','FR01'),
('UC02 Submit requisition','Requester','At least one active item exists.','1. Create a draft. 2. Add items, quantities, needed dates and justification. 3. Submit for approval.','Incomplete lines remain in draft with validation messages.','Request becomes Pending approval.','FR05'),
('UC03 Decide requisition','Approver','A requisition is pending and assigned for review.','1. Open the request. 2. Review lines and justification. 3. Approve or reject and record the decision.','If the request has already been decided, refresh its status.','Decision, actor and time are recorded.','FR05, FR09'),
('UC04 Create purchase order','Buyer','An approved requisition has unallocated quantities.','1. Select approved lines. 2. Choose an active supplier and currency. 3. Enter unit prices and quantities. 4. Save the order.','Reject quantities exceeding the remaining approved amount.','Order references the requisition and records allocated quantities.','FR06'),
('UC05 Receive goods','Warehouse operator','An open purchase order has outstanding quantities.','1. Select the order and warehouse. 2. Enter received quantities. 3. Validate remaining quantities. 4. Post receipt and stock movements together.','Reject excess quantities or stale balances and show the current remainder.','Receipt and stock ledger are updated; order becomes Partially received or Received.','FR03, FR07, FR09'),
('UC06 Issue stock','Warehouse operator','Stock is available in the selected warehouse.','1. Select item and warehouse. 2. Enter quantity and reference. 3. Validate availability. 4. Post issue.','If stock is insufficient, leave balances unchanged.','A stock issue movement is recorded.','FR03'),
('UC07 Transfer stock','Warehouse operator','Source and destination warehouses are active.','1. Select distinct warehouses and item. 2. Enter quantity. 3. Validate source availability. 4. Post paired movements.','If either movement fails, roll back both.','Source decreases and destination increases by the same quantity.','FR04'),
('UC08 Adjust stock','Inventory manager','A discrepancy has been identified.','1. Enter item, warehouse, difference and reason. 2. Review the proposed balance. 3. Approve and post the adjustment.','Reject an adjustment that violates the negative-stock policy.','Adjustment and approval details are retained.','FR04, FR09'),
('UC09 Review stock report','Finance viewer','Posted stock records exist.','1. Open the stock report. 2. Filter by warehouse or item. 3. Review quantities and movement references.','Show an empty result when filters match no records.','Report reflects posted transactions for the selected filters.','FR08')]
for title,actor,pre,flow,alt,post,ref in cases:
 sub(d,title)
 p(d,'Actor — '+actor)
 p(d,'Precondition — '+pre)
 p(d,'Main flow — '+flow)
 p(d,'Exception — '+alt)
 p(d,'Outcome — '+post)
 p(d,'Requirement reference — '+ref)
save(d,'02-Use-Cases.docx')
d=new('Inventory and procurement user stories')
h(d,'Backlog guidance')
p(d,'The following stories are proposed for refinement. Priority indicates suggested release order. Acceptance criteria describe observable behavior; approval thresholds and costing rules remain open.')
stories=[
('US01','Item records','High','administrator','maintain item records','transactions use consistent item codes',['A new item with a unique code and required fields can be saved.','A duplicate code is rejected with a clear message.','Inactive items cannot be used in new transactions.'],'FR01'),
('US02','Supplier records','High','buyer','maintain supplier contacts','I can select a supplier for an order',['A supplier can be saved with a name and active status.','Inactive suppliers are excluded from new order selection.'],'FR02'),
('US03','Stock visibility','High','warehouse operator','view stock by warehouse','I can confirm availability before issuing goods',['The view shows item and warehouse quantities.','An issue cannot exceed available stock under the proposed policy.'],'FR03'),
('US04','Purchase request','High','requester','submit a requisition','my purchasing need can be reviewed',['A draft can be edited before submission.','Submission requires at least one valid line and a justification.','A submitted request shows Pending approval.'],'FR05'),
('US05','Approval decision','High','approver','approve or reject a request','buyers can act on reviewed needs',['Only a pending assigned request can be decided.','A rejection requires a reason.','The decision records actor and time.'],'FR05, FR09'),
('US06','Purchase order','High','buyer','create an order from approved lines','ordered quantities remain traceable',['An active supplier and valid unit prices are required.','Allocated quantity cannot exceed the approved remainder.','The order links back to its source lines.'],'FR06'),
('US07','Partial receipt','High','warehouse operator','receive part of an order','stock reflects deliveries as they arrive',['A valid partial receipt increases stock once.','The order shows received and outstanding quantities.','An excess receipt is rejected without changing stock.'],'FR07'),
('US08','Warehouse transfer','High','warehouse operator','transfer stock between warehouses','balances reflect physical movement',['Source and destination must differ.','Both movements post together or neither posts.','Insufficient source stock prevents posting.'],'FR04'),
('US09','Stock adjustment','High','inventory manager','post an approved adjustment','recorded stock can be reconciled',['A reason is required.','The resulting balance must follow the agreed stock policy.','The movement retains the approving actor and reference.'],'FR04, FR09'),
('US10','Reorder report','Medium','buyer','see low-stock items','I can identify replenishment needs',['Items below the configured reorder point appear for the selected warehouse.','The report shows item, warehouse, quantity and reorder point.'],'FR08'),
('US11','Movement history','Medium','finance viewer','review stock movements','I can reconcile changes in inventory',['Filters include item, warehouse and date range.','Each result shows quantity, movement type and reference.'],'FR08, FR09'),
('US12','Open orders','Medium','buyer','review outstanding orders','I can follow up on deliveries',['The report shows ordered, received and remaining quantities.','Fully received orders are excluded from the open-order view.'],'FR08')]
for ident,title,priority,role,want,benefit,criteria,refs in stories:
 sub(d,ident+' '+title)
 p(d,'Priority — '+priority)
 p(d,'As a '+role+', I want to '+want+' so that '+benefit+'.')
 bullets(d,criteria)
 p(d,'Requirement reference — '+refs)
h(d,'Definition of done')
p(d,'A story is ready for acceptance when its criteria pass in automated or documented manual tests, relevant business rules are reviewed, and the change is available in the agreed test environment.')
h(d,'Refinement decisions')
p(d,'Confirm approval routing, self-approval, stock reservation, reorder threshold behavior, returns and costing before committing dependent stories. The reorder report currently assumes a strict below-threshold comparison.')
save(d,'03-User-Stories.docx')
