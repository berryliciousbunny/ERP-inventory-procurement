from docx import Document
from docx.shared import Inches, Pt, RGBColor
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from pathlib import Path
out=Path.cwd()/'outputs'
out.mkdir(exist_ok=True)
def new(title,version='1.0'):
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
 d.add_paragraph('ERP Inventory & Procurement | Draft for review | Version '.replace(' | ',' • ')+version)
 f=s.footer.paragraphs[0]; f.alignment=1
 fld=OxmlElement('w:fldSimple'); fld.set(qn('w:instr'),'PAGE'); f._p.append(fld)
 return d
def h(d,t): d.add_heading(t,1)
def p(d,t): d.add_paragraph(t)
def sub(d,t): d.add_heading(t,2)
def bullets(d,items):
 for t in items: d.add_paragraph(t,'List Bullet')
def save(d,n): d.save(out/n)
def label(cell,t,size=11):
 q=cell.paragraphs[0]; q.paragraph_format.space_after=Pt(2)
 r=q.add_run(t); r.bold=True; r.font.name='Calibri'; r.font.size=Pt(size)
 return q
def shade(cell):
 e=OxmlElement('w:shd'); e.set(qn('w:val'),'clear'); e.set(qn('w:color'),'auto'); e.set(qn('w:fill'),'D9D9D9')
 cell._tc.get_or_add_tcPr().append(e)
def row_flag(row,name): row._tr.get_or_add_trPr().append(OxmlElement(name))
def table(d,widths):
 t=d.add_table(0,len(widths),'Table Grid'); t.autofit=False
 for col,w in zip(t.columns,widths): col.width=Inches(w)
 return t
def row(t,widths):
 r=t.add_row(); row_flag(r,'w:cantSplit')
 for cell,w in zip(r.cells,widths): cell.width=Inches(w)
 return r
def grid(d,widths,rows):
 t=table(d,widths)
 for i,values in enumerate(rows):
  r=row(t,widths)
  if i==0: row_flag(r,'w:tblHeader')
  for cell,v in zip(r.cells,values):
   if i==0: label(cell,v); shade(cell)
   else:
    q=cell.paragraphs[0]; q.paragraph_format.space_after=Pt(2); q.add_run(v).font.size=Pt(11)
def restart(d,style):
 """Returns a new numbering that starts at 1, so each scenario is numbered on its own."""
 numbering=d.part.numbering_part.element
 base=d.styles[style].element.pPr.numPr.numId.val
 num=numbering.add_num(numbering.num_having_numId(base).abstractNumId.val)
 num.add_lvlOverride(0).add_startOverride(1)
 return num.numId
def fill(d,cell,value,style=None):
 number=restart(d,style) if style=='List Number' else None
 for i,t in enumerate([value] if isinstance(value,str) else value):
  q=cell.paragraphs[0] if i==0 else cell.add_paragraph()
  if style and not isinstance(value,str): q.style=d.styles[style]
  if number is not None:
   n=q._p.get_or_add_pPr().get_or_add_numPr(); n.get_or_add_ilvl().val=0; n.get_or_add_numId().val=number
  q.paragraph_format.space_after=Pt(2); q.paragraph_format.line_spacing=1
  q.add_run(t).font.size=Pt(11)
def use_case(d,c):
 """Writes one use case on its own page, as the two tables of the use case template."""
 d.add_heading(c['id']+' '+c['title'],1).paragraph_format.page_break_before=True
 widths=[1.6,4.9]
 t=table(d,widths)
 for name,key,style in [('Use Case:','title',None),('Primary Actor:','actor',None),('Goal in Context:','goal',None),('Preconditions:','pre','List Bullet'),('Trigger:','trigger',None),('Scenario:','steps','List Number'),('Exceptions:','exc','List Bullet')]:
  r=row(t,widths); label(r.cells[0],name); fill(d,r.cells[1],c[key],style)
 gap=d.add_paragraph(); gap.paragraph_format.space_after=Pt(0)
 t=table(d,widths)
 r=row(t,widths); head=r.cells[0].merge(r.cells[1]); label(head,'Optional fields'); shade(head)
 for name,key in [('Priority:','priority'),('When available:',None),('Channel to actor:','channel'),('Secondary Actor:','second'),('Channels to Secondary Actors:','channel2'),('Open Issues:','issues')]:
  r=row(t,widths); label(r.cells[0],name); fill(d,r.cells[1],c[key] if key else NOW)
 # Keep the optional table on one page.
 for r in t.rows[:-1]:
  for cell in r.cells:
   for q in cell.paragraphs: q.paragraph_format.keep_with_next=True
d=new('ERP requirements','1.1')
h(d,'Purpose and scope')
p(d,'The web application tracks stock and manages purchasing from request through receipt. It gives everyone involved a shared record of quantities, approvals and supplier orders.')
p(d,'This version describes the application as it works now and marks what is not built yet. It covers a single organization with multiple warehouses. Open business rules, targets and ownership still need stakeholder confirmation.')
h(d,'Business objectives')
bullets(d,['Make available stock visible by item and warehouse.','Track purchasing from request to purchase order to receipt.','Reduce manual reconciliation through a traceable record of stock movements.','Give each person only the pages and actions their role needs.'])
h(d,'Scope')
p(d,'Included are logins and accounts, items, warehouses, suppliers, stock balances, requests, approvals, purchase orders, receipts, issues, moves between warehouses, stock corrections, movement history and an activity log.')
p(d,'Not built yet are draft requests, orders with several items, approval thresholds, date filters, stock reservations, returns and reversals.')
p(d,'Excluded are general ledger posting, invoicing and payment, payroll, manufacturing planning, forecasting and external ERP integrations.')
h(d,'Roles')
p(d,'Each account has exactly one role. The roles replace the seven business roles proposed in version 1.0.')
grid(d,[1.1,3.4,2.0],[['Role','Can do','Replaces'],
['Admin','Manages accounts, items, warehouses and suppliers. Reviews the activity log.','Administrator'],
['Employer','The manager. Approves or rejects requests, creates purchase orders, corrects stock counts, maintains suppliers, and reviews stock and movement history.','Approver, buyer, inventory manager, finance viewer'],
['Employee','Requests items and follows own requests. Receives deliveries, issues stock and moves it between warehouses.','Requester, warehouse operator']])
p(d,'')
p(d,'Suppliers are contacted outside the application and cannot log in.')
h(d,'Functional requirements')
for title,body in [
('FR01 Item and warehouse records','Admins add items with a unique code, name, unit and reorder point, and can deactivate or activate them. Admins add warehouses with a unique code and name. Inactive items cannot be requested, ordered, issued, moved or corrected, but goods already on order can still be received. Editing saved items and warehouses is not built.'),
('FR02 Supplier records','Admins and Employers add suppliers with a name and contact, and can deactivate or activate them. Only active suppliers can be chosen for new orders. Editing saved suppliers is not built.'),
('FR03 Stock ledger','Record each stock movement with item, warehouse, quantity, type, reference, actor and time. Calculate stock from these movements. Never let stock fall below zero. Employees issue stock with a reason.'),
('FR04 Moves and corrections','Employees move stock between two different warehouses, and both movements are saved together or not at all. Employers correct a stock count with a reason. Original movements are kept. Reversals are not built.'),
('FR05 Requests','Employees submit requests with one item, a quantity, a needed date of today or later, and a reason. Employees see their own requests and the answers. Employers approve or reject pending requests, and a rejection needs a reason. Nobody can decide their own request. Drafts are not built.'),
('FR06 Purchase orders','Employers create orders from approved requests by choosing an active supplier, quantity, unit price and currency. A request can be split across several orders, but never beyond the approved quantity. Each order shows ordered and received quantities. Orders with several items are not built.'),
('FR07 Receiving','Employees record deliveries against open orders into a chosen warehouse. Partial deliveries are supported. Quantities above what is still to come are refused.'),
('FR08 Reporting','Employers see stock by warehouse, low stock, requests, orders and the latest 200 movements. Employees see stock and open deliveries. Lists can be filtered, for example by status, item or warehouse. Date filters are not built.'),
('FR09 Traceability','Record each saved operation in an activity log with the actor and time. Admins see the latest 200 entries. Link orders to their request, and receipts to their order. A user changing their own password is not logged.'),
('FR10 Login and access','Every page needs a login with a username and password. After login, each user sees the panel for their role. The server checks the role on every page and every change. Five wrong passwords lock the account for 15 minutes. Users can change their own password and log out.'),
('FR11 Account management','Admins add accounts, change roles, enable or disable accounts and reset passwords. Changing a role, disabling an account or resetting its password ends its open sessions. Admins cannot change their own account this way, so a working Admin always remains.')]:
 sub(d,title); p(d,body)
h(d,'Technical direction')
p(d,'The application uses ASP.NET Core MVC with C# on .NET 10, Entity Framework Core and SQL Server. It runs with the database in Docker. ASP.NET Core Identity handles accounts and passwords. Changes to stock and purchasing records run one at a time inside a database transaction, so simultaneous changes cannot overdraw stock.')
p(d,'Business rules are kept in services, separate from the pages and the database code. The main records are Item, Warehouse, Supplier, Requisition, Order, Movement, Event and the user account. The pages call a requisition a request. Quantities and prices are decimals with at most 4 decimal places.')
h(d,'Quality requirements')
bullets(d,['Validate required fields and quantities on the server.','Restrict every page and action to the assigned role, and record business changes.','Test stock calculations, approvals, partial receipts, simultaneous changes, logins and role permissions automatically.','Show clear validation messages and keep what the user entered, except passwords.','Require passwords of at least 10 characters with upper case, lower case and a digit.','Agree measurable response time, availability, retention and backup targets before shared use.'])
h(d,'Acceptance and milestones')
p(d,'Demonstrate an Employee request that an Employer approves and orders, a partial receipt that updates stock, and the resulting movement history. Confirm that opening stock plus movements equals closing stock, and that each role can open only its own pages.')
bullets(d,['Core inventory and purchasing — built.','SQL Server, logins and role panels — built.','Confirmation of open business rules — date and owner to be assigned.','User acceptance testing and handoff — date and owner to be assigned.'])
h(d,'Risks and decisions')
p(d,'Already settled in the application are that nobody can approve their own request, that stock cannot go below zero, and that low stock means strictly below the reorder point.')
p(d,'Still to confirm are approval thresholds, a second approval for stock corrections, unit conversions, costing method, currency policy, stock reservations, returns, opening balances and the source of master data.')
p(d,'Before shared or production use, the application needs HTTPS, a licensed SQL Server edition, a database account with fewer rights and backups.')
save(d,'01-ERP-Requirements.docx')
d=new('Inventory and procurement use cases','1.1')
h(d,'Scope and conventions')
p(d,'These use cases describe the application as it works now. Each one starts on its own page and follows the use case template adapted by Pressman and Maxim from Cockburn. UC01 to UC09 keep the numbers they had in version 1.0.')
p(d,'There are three actors, and each account has exactly one of these roles.')
bullets(d,['Admin manages accounts, items, warehouses and suppliers, and reviews the activity log.','Employer is the manager who answers requests, creates purchase orders, corrects stock counts and maintains suppliers.','Employee requests items, receives deliveries, and issues and moves stock.'])
p(d,'Loading sample data is a setup aid for an empty workspace, so it has no use case.')
h(d,'Exceptions that apply to every use case')
bullets(d,[
'The session has ended, for example after 8 hours without activity. The system shows the login page. The actor logs in and starts again.',
'The actor opens a page or action that belongs to another role. The system shows "You don\'t have access to this" and changes nothing. The actor returns to their own panel.',
'A form was left open too long and is no longer valid. The system shows "This page is out of date" and saves nothing. The actor opens the form again.',
'A list on the form has no choices yet. The system says there is nothing to choose and does not show the form. The actor selects Go back and has the missing record added first.',
'The database cannot be reached. The system shows "Something went wrong". The actor checks their panel to see whether the change was saved before trying again.'])
WEB='Web browser, '
NOW='Current version'
QTY='The quantity is zero, negative, above 1 billion or has more than 4 decimal places. The system refuses it. The actor corrects the quantity and saves again.'
NOTE='The actor chooses Other as the reason and leaves the note empty. The system shows "Add a note when you choose Other." The actor adds a note and saves again.'
PASSWORD='The password is shorter than 10 characters or lacks an upper case letter, a lower case letter or a digit. The system lists what is missing. The actor enters a stronger password.'
SELF='The Admin tries to change their own account. The system refuses, so that a working Admin always remains. Another Admin makes the change.'
# One entry per use case, in the order of the template's fields. The last value is the requirement reference.
cases=[
dict(id='UC01',title='Add an item',actor='Admin',
 goal='Add a new item to the catalogue so that it can be requested, ordered and kept in stock.',
 pre=['The Admin is logged in.','The item code is not in use.'],
 trigger='The Admin selects Add an item on the Items page or in the New action menu.',
 steps=['The system shows the Add an item form.','The Admin enters a short unique item code and a name.','The Admin chooses the unit the item is counted in, such as each, box or kg.','The Admin enters the reorder point, or leaves it at 0.','The Admin selects Save.','The system checks the values and stores the code in upper case.','The system saves the item as Active and records the change in the activity log.','The system shows the Items page with a confirmation and the new item.'],
 exc=['Another item already has the code. The system shows "Duplicate item code." and keeps the entered values. The Admin enters a different code.','The code or name is empty or longer than 250 characters. The system says which one. The Admin corrects it and saves again.','The reorder point is negative, above 1 billion or has more than 4 decimal places. The system refuses it. The Admin enters a valid number.'],
 priority='High. Requests, orders and stock all depend on items.',channel=WEB+'Items page and Add an item form.',
 second='None.',channel2='Not applicable.',issues='An item cannot be edited after it is saved; only its status can change. Unit conversions are not decided.',ref='FR01'),
dict(id='UC02',title='Submit a purchase request',actor='Employee',
 goal='Ask the manager to buy an item that is needed by a certain date.',
 pre=['The Employee is logged in.','At least one active item exists.'],
 trigger='The Employee selects Request an item on the Home page, the My requests page or in the New action menu.',
 steps=['The system shows the request form with the active items and today as the needed date.','The Employee chooses an item and enters the quantity.','The Employee chooses the date the item is needed by.','The Employee chooses a reason, such as Running low or New project, and may add a note.','The Employee selects Save.','The system checks the values and saves the request as Pending under the Employee\'s name.','The system gives the request a number, such as REQ-12, and records it in the activity log.','The system shows My requests with a confirmation and the new request.'],
 exc=[QTY,'The needed date is in the past. The system shows "Needed date must be today or later." The Employee chooses a later date.',NOTE,'The item was deactivated while the form was open. The system shows "Active item not found." The Employee chooses another item or asks the Admin to activate it.'],
 priority='High. Every purchase starts with a request.',channel=WEB+'My requests page and Request an item form.',
 second='Employer, who answers the request (UC03).',channel2='Web browser. The request appears on the Employer\'s Home and Requests pages.',issues='Each request holds one item. Drafts are not available, and a submitted request cannot be edited or withdrawn. No email is sent.',ref='FR05'),
dict(id='UC03',title='Approve or reject a request',actor='Employer',
 goal='Decide whether an Employee\'s request should be bought.',
 pre=['The Employer is logged in.','The request is Pending.','The Employer did not submit the request.'],
 trigger='A request is waiting for an answer, and the Employer opens the Requests page.',
 steps=['The Employer reviews the item, quantity, needed date, requester and reason in the list.','The Employer selects Approve or Reject beside the request.','The system shows the decision form with the request and the decision already chosen.','The Employer chooses a reason and may add a note. A reason is optional when approving and required when rejecting.','The Employer selects Save.','The system changes the request to Approved or Rejected and stores the reason.','The system records the decision, the Employer and the time in the activity log.','The system shows the Requests page. An approved request now offers Order.'],
 exc=['The Employer rejects without giving a reason. The system asks for a rejection reason. The Employer chooses one and saves again.',NOTE,'Someone else has already decided the request. The system shows "Pending request not found." The Employer returns to the Requests page and checks its status.','The Employer submitted the request earlier, before their role changed. The system shows "You cannot decide your own request." Another Employer decides it.'],
 priority='High. Nothing can be ordered without approval.',channel=WEB+'Home page, Requests page and decision form.',
 second='Employee, who submitted the request.',channel2='Web browser. The answer and reason appear on the Employee\'s My requests page (UC21).',issues='A decision cannot be changed after it is saved. Approval thresholds are not decided, so any Employer can approve any quantity.',ref='FR05, FR09'),
dict(id='UC04',title='Create a purchase order',actor='Employer',
 goal='Order all or part of an approved request from a supplier.',
 pre=['The Employer is logged in.','An approved request has a quantity that is not yet ordered.','At least one active supplier exists.'],
 trigger='The Employer selects Order beside an approved request, or Create a purchase order on the Orders page.',
 steps=['The system shows the order form. When opened from a request, the request and its remaining quantity are filled in.','The Employer chooses the approved request if it is not filled in, and the system fills in the remaining quantity.','The Employer chooses an active supplier.','The Employer keeps the quantity, or lowers it to split the request across several orders.','The Employer enters the price for one and chooses the currency.','The Employer selects Save.','The system checks the values, saves the order and gives it a number, such as PO-7.','The system records the order in the activity log and shows it on the Orders page as Ordered.'],
 exc=['The quantity is more than the approved quantity that is left. The system shows "Quantity exceeds unallocated approval." The Employer lowers the quantity.','The quantity or price is zero, negative, above 1 billion or has more than 4 decimal places. The system refuses it. The Employer corrects the value.','The supplier was deactivated while the form was open. The system shows "Active supplier not found." The Employer chooses another supplier.','The requested item has been deactivated. The system shows "Active item not found." The Employer asks the Admin to activate the item (UC17).'],
 priority='High. It turns an approval into a purchase.',channel=WEB+'Requests page, Orders page and order form.',
 second='Supplier, who delivers the goods. Employee, who receives them (UC05).',channel2='The Supplier has no access to the system, so the Employer contacts them by email or phone. The Employee sees the order on the Deliveries page.',issues='An order holds one item and cannot be edited or cancelled. The system does not send the order to the supplier. Currency and costing policies are not decided.',ref='FR06'),
dict(id='UC05',title='Receive a delivery',actor='Employee',
 goal='Add delivered goods to stock and update what is still to come on the order.',
 pre=['The Employee is logged in.','A purchase order has a quantity still to come.','At least one warehouse exists.'],
 trigger='Goods arrive, and the Employee selects Receive beside the order on the Deliveries page.',
 steps=['The system shows the delivery form with the order and the quantity still to come filled in.','The Employee counts the goods and compares them with the order.','The Employee chooses the warehouse where the goods will be kept.','The Employee keeps the quantity, or lowers it when only part of the order arrived.','The Employee selects Save.','The system adds the quantity to the received total on the order.','The system adds the goods to stock as a Receipt movement linked to the order, and records it in the activity log.','The system shows the Deliveries page. The order stays there until everything has arrived.'],
 exc=['The quantity is more than what is still to come. The system shows "Receipt exceeds outstanding quantity." and changes no stock. The Employee enters at most the outstanding quantity and tells the Employer about the extra goods.',QTY,'Someone else received the order while the form was open. The system applies the same quantity check to the new outstanding amount. The Employee checks the Deliveries page before trying again.'],
 priority='High. It is how purchased goods enter stock.',channel=WEB+'Deliveries page and Receive a delivery form.',
 second='Supplier, who delivers the goods. Employer, who follows the order.',channel2='The Supplier delivers in person and does not use the system. The Employer sees Partly received or Received on the Orders page.',issues='Returns to the supplier and receipt reversals are not available. The rule for accepting extra goods is not decided. Goods on order can still be received after the item is deactivated.',ref='FR07, FR03'),
dict(id='UC06',title='Issue stock',actor='Employee',
 goal='Hand items out of a warehouse and keep the recorded stock correct.',
 pre=['The Employee is logged in.','The item is active.','The warehouse holds at least the quantity needed.'],
 trigger='Someone needs items from stock, and the Employee selects Issue stock on the Stock page or in the New action menu.',
 steps=['The system shows the Issue stock form.','The Employee chooses the item and the warehouse to take it from.','The Employee enters the quantity.','The Employee chooses what it is for, such as Team use or Project, and may add a note or reference number.','The Employee selects Save.','The system checks that the warehouse holds enough stock.','The system lowers the stock with an Issue movement and records it in the activity log.','The system shows the Stock page with a confirmation and the new quantity.'],
 exc=['The warehouse does not hold enough. The system shows "Insufficient stock." and changes nothing. The Employee lowers the quantity, chooses another warehouse or requests more (UC02).',QTY,NOTE,'The item was deactivated while the form was open. The system shows "Active item not found." The Employee asks the Admin to activate it (UC17).'],
 priority='High. It is a daily warehouse task.',channel=WEB+'Stock page and Issue stock form.',
 second='None.',channel2='Not applicable.',issues='Stock cannot be reserved in advance. An issue cannot be reversed; the Employer corrects a mistake with a stock correction (UC08).',ref='FR03'),
dict(id='UC07',title='Move stock between warehouses',actor='Employee',
 goal='Record that items have moved from one warehouse to another without changing the total stock.',
 pre=['The Employee is logged in.','The item is active.','At least two warehouses exist, and the first holds at least the quantity to move.'],
 trigger='The Employee selects Move stock on the Stock page or in the New action menu.',
 steps=['The system shows the Move stock form.','The Employee chooses the item.','The Employee chooses the warehouse it leaves and the warehouse it goes to.','The Employee enters the quantity.','The Employee chooses why it is moving, such as Restocking, and may add a note or reference number.','The Employee selects Save.','The system checks that the warehouses differ and that the first one holds enough.','The system saves a Transfer out and a Transfer in movement together, and records the move in the activity log.','The system shows the Stock page with both quantities updated.'],
 exc=['The same warehouse is chosen twice. The system shows "Warehouses must differ." The Employee chooses a different destination.','The first warehouse does not hold enough. The system shows "Insufficient source stock." and changes neither warehouse. The Employee lowers the quantity or chooses another source.',QTY,NOTE],
 priority='High. Stock per warehouse is wrong without it.',channel=WEB+'Stock page and Move stock form.',
 second='None.',channel2='Not applicable.',issues='The move is saved in one step, so goods in transit are not shown separately.',ref='FR04'),
dict(id='UC08',title='Correct a stock count',actor='Employer',
 goal='Make the recorded stock match what is really on the shelf.',
 pre=['The Employer is logged in.','The item is active and the warehouse exists.'],
 trigger='A count or incident shows that the recorded stock is wrong.',
 steps=['The Employer compares the counted quantity with the quantity on the Stock page and works out the difference.','The Employer selects Correct a stock count on the Stock page, and the system shows the form.','The Employer chooses the item and the warehouse.','The Employer chooses Add to stock or Remove from stock and enters the difference.','The Employer chooses what happened, such as Damaged or Lost, and may add a note.','The Employer selects Save.','The system checks that the stock will not fall below zero.','The system saves an Adjustment movement with the reason, the Employer and the time, and records it in the activity log.','The system shows the Stock page with the corrected quantity.'],
 exc=['The correction would take stock below zero. The system shows "Adjustment would make stock negative." and changes nothing. The Employer checks the count and the direction, then enters a smaller difference.',QTY,NOTE,'The Employer enters the full count instead of the difference. The system cannot detect this. The Employer checks the Stock page and saves a second correction if needed.'],
 priority='High. Purchasing decisions rely on correct stock.',channel=WEB+'Stock page and Correct a stock count form.',
 second='None.',channel2='Not applicable.',issues='One Employer both enters and approves a correction. Confirm whether a second person should approve it.',ref='FR04, FR09'),
dict(id='UC09',title='Review stock and movement history',actor='Employer',
 goal='See how much stock there is, what is running low and what changed it.',
 pre=['The Employer is logged in.'],
 trigger='The Employer opens the Stock page, or selects the low stock count on the Home page.',
 steps=['The system shows each item in each warehouse with its quantity, reorder point and level.','The Employer filters by warehouse or by stock level: Low, OK or Inactive.','The system shows only the matching rows. Low means the quantity in that warehouse is below the reorder point.','The Employer opens the History page to see why a quantity changed.','The system shows the latest 200 movements with time, type, item, warehouse, change, reason or record, and who made it.','The Employer filters by item, warehouse or movement type.','The Employer decides whether to follow up, for example with a stock correction (UC08).'],
 exc=['No record matches the filters. The system shows "Nothing to show here." The Employer sets a filter back to All.','The movement is older than the latest 200. The History page does not show it. The Employer asks whoever maintains the database to look it up.'],
 priority='Medium. It supports decisions but changes no data.',channel=WEB+'Home, Stock and History pages.',
 second='Employee, who can also view stock levels but not the history.',channel2='Web browser. Employees use their own Stock page.',issues='There is no date filter, export or print view. Times on the History page are in UTC.',ref='FR08, FR03'),
dict(id='UC10',title='Log in',actor='Admin, Employer or Employee',
 goal='Open the panel for the actor\'s role.',
 pre=['The actor has an enabled account.','The actor is not logged in.'],
 trigger='The actor opens the application or any page that needs a login.',
 steps=['The system shows the login page.','The actor enters their username and password.','The actor selects Log in.','The system checks the password, and that the account is enabled and not locked.','The system starts a session and finds the actor\'s role.','The system shows the Home page of the Admin, Employer or Employee panel.'],
 exc=['The username or password is wrong, or the account is disabled or locked. The system shows one message for all of these, so it does not reveal which accounts exist. The actor checks the details and tries again.','The actor enters a wrong password five times. The system locks the account for 15 minutes. The actor waits, or asks an Admin to reset the password (UC16), which also removes the lock.','The actor has forgotten the password. The login page has no reset link. The actor asks an Admin to reset it (UC16).'],
 priority='High. Every other use case needs a login.',channel=WEB+'login page.',
 second='None.',channel2='Not applicable.',issues='HTTPS must be set up before shared use, because passwords are sent through this page.',ref='FR10'),
dict(id='UC11',title='Log out',actor='Admin, Employer or Employee',
 goal='End the session so that nobody else can use the account on this device.',
 pre=['The actor is logged in.'],
 trigger='The actor opens the menu with their username and selects Log out.',
 steps=['The system ends the session in this browser.','The system shows the login page with "You have been logged out."','The actor closes the browser or lets another person log in.'],
 exc=['The session had already ended. The system shows the login page or an out-of-date page message. The actor needs to do nothing more.'],
 priority='Medium. It matters most on shared computers.',channel=WEB+'user menu at the top of every page.',
 second='None.',channel2='Not applicable.',issues='None.',ref='FR10'),
dict(id='UC12',title='Change own password',actor='Admin, Employer or Employee',
 goal='Replace the actor\'s own password with a new one.',
 pre=['The actor is logged in.','The actor knows their current password.'],
 trigger='The actor opens the menu with their username and selects Change password.',
 steps=['The system shows the Change password form and the password rules.','The actor enters the current password.','The actor enters the new password twice.','The actor selects Change password.','The system checks the current password, the rules and that both new passwords match.','The system saves the new password and ends the actor\'s sessions on other devices.','The system shows the actor\'s Home page with "Password changed."'],
 exc=['The new passwords differ. The system shows "The new passwords do not match." The actor enters them again.','The current password is wrong. The system refuses the change. The actor enters it again, or asks an Admin for a reset (UC16).',PASSWORD],
 priority='Medium. New users should replace the password they were given.',channel=WEB+'Change password page.',
 second='None.',channel2='Not applicable.',issues='The system does not make new users change their first password, and it does not record this change in the activity log.',ref='FR10'),
dict(id='UC13',title='Add an account',actor='Admin',
 goal='Give a new person a login with the right role.',
 pre=['The Admin is logged in.','The username is not in use.'],
 trigger='The Admin selects Add an account on the Accounts page or in the New action menu.',
 steps=['The system shows the Add an account form and the password rules.','The Admin enters a username.','The Admin chooses the role: Admin, Employer or Employee.','The Admin enters a first password.','The Admin selects Save.','The system checks the values, then creates an enabled account with that role.','The system records the new account and its role in the activity log.','The system shows the Accounts page with the new account.','The Admin gives the username and password to the new user.'],
 exc=['The username is already taken or contains characters that are not allowed, such as spaces. The system says so. The Admin enters another username.',PASSWORD],
 priority='High. Nobody can use the system without an account.',channel=WEB+'Accounts page and Add an account form.',
 second='New user, who receives the login.',channel2='The Admin passes on the login outside the system, in person or by another private way.',issues='The system does not send invitations. An account can have only one role.',ref='FR11'),
dict(id='UC14',title='Change an account\'s role',actor='Admin',
 goal='Give someone the panel and permissions of a different role.',
 pre=['The Admin is logged in.','The account belongs to someone else.'],
 trigger='The Admin selects Role beside an account on the Accounts page.',
 steps=['The system shows the Change a role form with the account already chosen.','The Admin chooses the new role.','The Admin selects Save.','The system replaces the old role and ends the user\'s open sessions.','The system records the change in the activity log.','The system shows the Accounts page with the new role.','The user logs in again and sees the panel for the new role.'],
 exc=[SELF,'The user was in the middle of a task. Their unsaved work is lost when the session ends. The Admin warns them first, and the user starts the task again if the new role allows it.'],
 priority='Medium. Roles change less often than accounts are added.',channel=WEB+'Accounts page and Change a role form.',
 second='Account owner, whose access changes.',channel2='Web browser, at the next login. The Admin tells them about the change outside the system.',issues='An Employee who becomes an Employer cannot decide requests they submitted earlier.',ref='FR11'),
dict(id='UC15',title='Enable or disable an account',actor='Admin',
 goal='Stop someone from logging in, or let them log in again, while keeping their records.',
 pre=['The Admin is logged in.','The account belongs to someone else.'],
 trigger='The Admin selects Disable or Enable beside an account on the Accounts page.',
 steps=['The system shows the form with the account and the new status already chosen.','The Admin checks both.','The Admin selects Save.','The system saves the status and ends any open sessions of that account.','The system records the change in the activity log.','The system shows the Accounts page with the new status.'],
 exc=[SELF,'The wrong account was changed. The Admin repeats the steps with the opposite status. The user then logs in again.'],
 priority='High. Access must end when someone leaves.',channel=WEB+'Accounts page and account status form.',
 second='Account owner, whose access changes.',channel2='Web browser. A disabled user sees the general login error, so the Admin tells them outside the system.',issues='Accounts cannot be deleted. Retention rules are not decided.',ref='FR11'),
dict(id='UC16',title='Reset a password',actor='Admin',
 goal='Help someone who has forgotten their password or is locked out.',
 pre=['The Admin is logged in.','The account belongs to someone else.','The Admin has confirmed who is asking.'],
 trigger='A user asks for help, and the Admin selects Password beside their account on the Accounts page.',
 steps=['The system shows the Reset a password form with the account already chosen.','The Admin enters a new password.','The Admin selects Save.','The system saves the password, removes any lock and ends the user\'s open sessions.','The system records the reset in the activity log, without the password.','The system shows the Accounts page with a confirmation.','The Admin gives the new password to the user, who logs in and changes it (UC12).'],
 exc=[PASSWORD,SELF+' To change their own password, the Admin uses Change password (UC12).','The user still cannot log in because the account is disabled. The Admin enables it (UC15).'],
 priority='High. It is the only way back in after a forgotten password.',channel=WEB+'Accounts page and Reset a password form.',
 second='Account owner, who asked for help.',channel2='In person, by phone or by another private way outside the system.',issues='Users cannot reset a forgotten password themselves.',ref='FR11'),
dict(id='UC17',title='Change an item\'s status',actor='Admin',
 goal='Stop an item from being used, or bring it back, while keeping its history.',
 pre=['The Admin is logged in.','The item exists.'],
 trigger='The Admin selects Deactivate or Activate beside an item on the Items page.',
 steps=['The system shows the form with the item and the new status already chosen.','The Admin checks both.','The Admin selects Save.','The system saves the status and records the change in the activity log.','The system shows the Items page with the new status.','The system leaves an inactive item out of the forms for requests, issues, moves and corrections.'],
 exc=['The wrong item was changed. The Admin repeats the steps with the opposite status.','The item still has stock. The system allows the change, but that stock cannot be issued, moved or corrected. The Admin activates the item again until the stock is used up.','The item has an approved request that is not ordered yet. The system refuses the order while the item is inactive. The Admin activates the item if the order should go ahead.'],
 priority='Medium. It keeps the lists free of items no longer used.',channel=WEB+'Items page and item status form.',
 second='None.',channel2='Not applicable.',issues='Confirm whether deactivating an item that still has stock should show a warning.',ref='FR01'),
dict(id='UC18',title='Add a warehouse',actor='Admin',
 goal='Add a new place where stock can be kept.',
 pre=['The Admin is logged in.','The warehouse code is not in use.'],
 trigger='The Admin selects Add a warehouse on the Warehouses page or in the New action menu.',
 steps=['The system shows the Add a warehouse form.','The Admin enters a short unique code, such as NORTH, and a name.','The Admin selects Save.','The system checks the values and stores the code in upper case.','The system saves the warehouse and records it in the activity log.','The system shows the Warehouses page. The warehouse can now be chosen for deliveries, issues, moves and corrections.'],
 exc=['Another warehouse already has the code. The system shows "Duplicate warehouse code." The Admin enters a different code.','The code or name is empty or longer than 250 characters. The system says which one. The Admin corrects it and saves again.'],
 priority='High. Stock cannot be received without a warehouse.',channel=WEB+'Warehouses page and Add a warehouse form.',
 second='None.',channel2='Not applicable.',issues='A warehouse cannot be edited, deactivated or removed after it is saved.',ref='FR01'),
dict(id='UC19',title='Add a supplier',actor='Employer or Admin',
 goal='Add a company to buy from so that it can be chosen on purchase orders.',
 pre=['The actor is logged in as Employer or Admin.'],
 trigger='The actor selects Add a supplier on the Suppliers page or in the New action menu.',
 steps=['The system shows the Add a supplier form.','The actor enters the supplier\'s name.','The actor enters a contact, such as an email address or phone number.','The actor selects Save.','The system saves the supplier as Active and records it in the activity log.','The system shows the Suppliers page. The supplier can now be chosen on purchase orders.'],
 exc=['The name or contact is empty or longer than 250 characters. The system says which one. The actor corrects it and saves again.','The supplier is already in the list. The system does not check for this and saves a second record. The actor deactivates the extra one (UC20).'],
 priority='High. An order needs a supplier.',channel=WEB+'Suppliers page and Add a supplier form.',
 second='Supplier, whose details are recorded.',channel2='Email or phone outside the system. Suppliers cannot log in.',issues='A supplier\'s details cannot be edited after saving. Confirm whether duplicate names should be refused.',ref='FR02'),
dict(id='UC20',title='Change a supplier\'s status',actor='Employer or Admin',
 goal='Stop buying from a supplier, or start again, while keeping past orders.',
 pre=['The actor is logged in as Employer or Admin.','The supplier exists.'],
 trigger='The actor selects Deactivate or Activate beside a supplier on the Suppliers page.',
 steps=['The system shows the form with the supplier and the new status already chosen.','The actor checks both.','The actor selects Save.','The system saves the status and records the change in the activity log.','The system shows the Suppliers page with the new status.','The system leaves an inactive supplier out of new purchase orders.'],
 exc=['The wrong supplier was changed. The actor repeats the steps with the opposite status.','The supplier still has open orders. The system keeps them, and deliveries can still be received. The actor contacts the supplier if the goods are no longer wanted.'],
 priority='Medium. It prevents orders to suppliers no longer used.',channel=WEB+'Suppliers page and supplier status form.',
 second='None.',channel2='Not applicable.',issues='Open orders cannot be cancelled in the system.',ref='FR02'),
dict(id='UC21',title='Follow own requests',actor='Employee',
 goal='See whether requests were approved and why.',
 pre=['The Employee is logged in.'],
 trigger='The Employee opens My requests, or selects a request count on the Home page.',
 steps=['The system shows only the Employee\'s own requests, newest first, with item, quantity, needed date, reason and status.','The Employee filters by Pending, Approved or Rejected.','The Employee reads the status and the reason given with the answer, if there is one.','For an approved request, the Employee opens the Deliveries page to see whether the item is on order.','The system shows the orders that still have goods to come.'],
 exc=['No request matches the filter. The system shows "Nothing to show here." The Employee sets the filter back to All.','The request was rejected. The Employee reads the reason and submits a new request with the missing details (UC02).','The request stays Pending near its needed date. The Employee contacts the Employer outside the system.'],
 priority='Medium. It saves asking the manager for updates.',channel=WEB+'Home, My requests and Deliveries pages.',
 second='Employer, who answers the requests (UC03).',channel2='Web browser, through the Employer\'s Requests page.',issues='The Employee is not notified of an answer. The Deliveries page lists every open order by item and does not show which request it belongs to.',ref='FR05'),
dict(id='UC22',title='Review the activity log',actor='Admin',
 goal='Find out what was changed, when and by whom.',
 pre=['The Admin is logged in.'],
 trigger='The Admin opens the Activity page, or selects See all activity on the Home page.',
 steps=['The system shows the latest 200 changes, newest first, with what happened, the record, who did it and when.','The Admin filters by what happened or by who did it.','The system shows only the matching entries.','The Admin finds the entry and follows up with the person if needed.'],
 exc=['No entry matches the filters. The system shows "Nothing to show here." The Admin sets a filter back to All.','The change is older than the latest 200. The page does not show it. The Admin has it looked up in the database.'],
 priority='Medium. It supports checks and problem solving.',channel=WEB+'Home and Activity pages.',
 second='None.',channel2='Not applicable.',issues='There is no date filter or export. How long entries are kept is not decided.',ref='FR09')]
h(d,'Use case overview')
grid(d,[2.7,2.2,1.6],[['Use case','Primary actor','Requirement']]+[[c['id']+' '+c['title'],c['actor'],c['ref']] for c in cases])
p(d,'')
p(d,'Requirement numbers refer to the ERP requirements document.')
for c in cases:
 use_case(d,c)
save(d,'02-Use-Cases.docx')
d=new('Inventory and procurement user stories','1.1')
h(d,'Backlog guidance')
p(d,'These stories use the three roles in the application: Admin, Employer (the manager) and Employee. US01 to US12 keep their numbers from version 1.0. US01 to US18 are built, and their acceptance criteria describe how the application behaves now. Ideas that are not built yet are listed at the end.')
p(d,'Priority shows the relative importance of each story. Approval thresholds and costing rules remain open.')
stories=[
('US01','Item records','High','Admin','add items and control their status','everyone uses the same item codes',['An item with a unique code, name, unit and reorder point can be saved.','A duplicate code is refused with a clear message.','Inactive items cannot be chosen for new requests, issues, moves or corrections.'],'FR01'),
('US02','Supplier records','High','Employer','add suppliers and control their status','I can choose a supplier for an order',['A supplier can be saved with a name and contact.','Inactive suppliers cannot be chosen for new orders.','An Admin can do the same.'],'FR02'),
('US03','Stock visibility','High','Employee','view and issue stock by warehouse','I can check what is available before I hand it out',['The Stock page shows the quantity of each item in each warehouse.','An issue needs a reason and lowers the stock.','An issue above the available stock is refused.'],'FR03'),
('US04','Purchase request','High','Employee','submit a request for an item','my manager can review what I need',['A request needs an active item, a quantity above zero, a needed date and a reason.','A needed date in the past is refused.','A submitted request shows Pending.'],'FR05'),
('US05','Approval decision','High','Employer','approve or reject a request','only needed items are bought',['Only a pending request can be decided.','A rejection needs a reason.','Nobody can decide their own request.','The activity log records who decided and when.'],'FR05, FR09'),
('US06','Purchase order','High','Employer','create an order from an approved request','every purchase can be traced to its request',['An active supplier, a unit price above zero and a currency are required.','The ordered quantity cannot exceed what is left of the approved quantity.','The Orders page shows which request each order is for.'],'FR06'),
('US07','Partial receipt','High','Employee','receive all or part of an order','stock is correct as deliveries arrive',['A partial receipt increases stock once in the chosen warehouse.','The order shows received and outstanding quantities.','A receipt above the outstanding quantity is refused and stock does not change.'],'FR07'),
('US08','Move between warehouses','High','Employee','move stock between warehouses','the records match where the goods are',['The two warehouses must differ.','Both movements are saved together or not at all.','A move above the available stock is refused.'],'FR04'),
('US09','Stock correction','High','Employer','correct a stock count','the recorded stock matches the shelf',['A reason is required.','A correction that takes stock below zero is refused.','The movement keeps the reason, the Employer and the time.'],'FR04, FR09'),
('US10','Low stock','Medium','Employer','see which items are low','I know what to buy next',['The Home page counts the low stock levels.','The Stock page can be filtered to show only low stock.','Low means strictly below the reorder point in that warehouse.'],'FR08'),
('US11','Movement history','Medium','Employer','review stock movements','I can explain changes in stock',['The latest 200 movements can be filtered by item, warehouse and type.','Each row shows the time, type, change, reason or record, and who made it.'],'FR08, FR09'),
('US12','Open orders','Medium','Employer','review orders that have not fully arrived','I can follow up on deliveries',['The Orders page shows ordered and received quantities.','Orders can be filtered by status and supplier.','Employees see only orders with goods still to come on the Deliveries page, without prices.'],'FR08'),
('US13','Login','High','user of any role','log in with my own account','I see only the pages I need',['A correct username and password open the panel for the role.','A failed login shows one general message that does not reveal whether the account exists.','Five wrong passwords lock the account for 15 minutes.','Logging out ends the session.'],'FR10'),
('US14','Own password','Medium','user of any role','change my own password','only I know it',['The current password is required.','The new password must follow the password rules and be entered twice.'],'FR10'),
('US15','Accounts','High','Admin','add accounts and set their roles','each person gets the right access',['An account needs a unique username, one role and a valid password.','A role change ends the user\'s open sessions and applies at the next login.','An Admin cannot change their own role.'],'FR11'),
('US16','Account access','High','Admin','disable accounts and reset passwords','access is stopped or restored when needed',['A disabled account cannot log in, and its open sessions end.','A password reset also removes a lock.','An Admin cannot disable their own account.'],'FR11'),
('US17','Own requests','Medium','Employee','follow my requests','I know the answer without asking',['Only my own requests are shown.','Each request shows its status and any reason given with the answer.','Requests can be filtered by status.'],'FR05'),
('US18','Activity log','Medium','Admin','see who changed what','I can check changes and solve problems',['The latest 200 entries show what happened, the record, who did it and when.','Entries can be filtered by what happened and by person.'],'FR09')]
for ident,title,priority,role,want,benefit,criteria,refs in stories:
 sub(d,ident+' '+title)
 p(d,'Priority — '+priority)
 p(d,'As '+('an ' if role[0] in 'AE' else 'a ')+role+', I want to '+want+' so that '+benefit+'.')
 bullets(d,criteria)
 p(d,'Requirement reference — '+refs)
h(d,'Not built yet')
bullets(d,['Save a request as a draft and edit it before submitting.','Put several items on one request or order.','Filter movements and activity by date.','Edit saved items, warehouses and suppliers.','Reserve stock, return goods to a supplier and reverse a movement.'])
h(d,'Definition of done')
p(d,'A story is ready for acceptance when its criteria pass in automated or documented manual tests, relevant business rules are reviewed, and the change is available in the agreed test environment.')
h(d,'Refinement decisions')
p(d,'Confirm approval thresholds, a second approval for stock corrections, stock reservation, returns and costing before committing dependent stories.')
save(d,'03-User-Stories.docx')
